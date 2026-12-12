// Decksplash Revived 1.9.23: SMAA for the game (dsr_smaa.dll, 32-bit Windows, Direct3D 11).
//
// The game ships no SMAA shader and a Unity 5.5 player can't compile shaders, so this small plugin runs the SMAA
// reference (Jimenez et al., MIT licence - LICENSE-SMAA.txt) on Direct3D 11 itself. The mod's image effect copies the
// finished picture into a texture of its own, hands this plugin that texture and an output texture (dsr_smaa_set),
// and Unity calls OnEvent on its render thread (GL.IssuePluginEvent), in order with its own drawing. The shaders are
// compiled once per quality, on a worker thread, with Windows' d3dcompiler_47.dll; until they are ready (or if they
// can't be made) the picture is copied through unchanged. Every piece of Direct3D state the passes touch is saved
// and put back, so Unity's own drawing carries on as before.
//
// Build (Linux, mingw-w64):
//   python3 make_embed.py <SMAA source folder> .
//   i686-w64-mingw32-g++ -O2 -s -shared -static -static-libgcc -static-libstdc++ -I<SMAA source>/Textures
//       -o dsr_smaa.dll dsr_smaa.cpp

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <stdio.h>
#include <string.h>
#include "AreaTex.h"
#include "SearchTex.h"
#include "smaa_embed.h"

#define DSR_EXPORT extern "C" __declspec(dllexport)

static const int kVersion = 1;
static const int kEventBase = 0x5DA0;   // event ids kEventBase .. kEventBase + kSlots - 1
static const int kSlots = 8;
static const int kQualities = 4;        // Low, Medium, High, Ultra

typedef HRESULT(WINAPI* PFN_Compile)(LPCVOID, SIZE_T, LPCSTR, const D3D_SHADER_MACRO*, ID3DInclude*, LPCSTR, LPCSTR,
                                      UINT, UINT, ID3DBlob**, ID3DBlob**);

template <class T> static void SafeRelease(T*& p) { if (p) { p->Release(); p = NULL; } }

// ---------------------------------------------------------------- shared state

static CRITICAL_SECTION g_lock;
static bool g_lockMade;
static char g_status[1024] = "not started";
static volatile LONG g_runs, g_copies;

static void Status(const char* fmt, ...)
{
    char buf[1024];
    va_list ap;
    va_start(ap, fmt);
    _vsnprintf(buf, sizeof(buf) - 1, fmt, ap);
    va_end(ap);
    buf[sizeof(buf) - 1] = 0;
    EnterCriticalSection(&g_lock);
    strcpy(g_status, buf);
    LeaveCriticalSection(&g_lock);
}

struct Slot { void* in; void* out; int w, h, quality; };
static Slot g_slots[kSlots];

// ---------------------------------------------------------------- shaders (compiled on a worker thread)

enum { kNone = 0, kCompiling = 1, kCompiled = 2, kFailed = 3, kMade = 4 };
static const char* const kEntry[6] = { "EdgeVS", "EdgePS", "WeightVS", "WeightPS", "BlendVS", "BlendPS" };
static const char* const kPreset[kQualities] = { "SMAA_PRESET_LOW", "SMAA_PRESET_MEDIUM", "SMAA_PRESET_HIGH", "SMAA_PRESET_ULTRA" };
static const char* const kQualityName[kQualities] = { "Low", "Medium", "High", "Ultra" };

struct Programs
{
    volatile LONG state;
    ID3DBlob* code[6];
    ID3D11VertexShader* vs[3];
    ID3D11PixelShader* ps[3];
};
static Programs g_prog[kQualities];
static PFN_Compile g_compile;

static PFN_Compile Compiler()
{
    if (g_compile) return g_compile;
    const char* names[] = { "d3dcompiler_47.dll", "d3dcompiler_46.dll", "d3dcompiler_43.dll" };
    for (int i = 0; i < 3 && !g_compile; i++)
    {
        HMODULE m = LoadLibraryA(names[i]);
        if (m) g_compile = (PFN_Compile)GetProcAddress(m, "D3DCompile");
    }
    return g_compile;
}

static DWORD WINAPI CompileThread(LPVOID arg)
{
    int q = (int)(INT_PTR)arg;
    Programs& p = g_prog[q];
    PFN_Compile compile = Compiler();
    if (!compile)
    {
        Status("can't make SMAA: Windows' shader compiler (d3dcompiler_47.dll) wasn't found");
        InterlockedExchange(&p.state, kFailed);
        return 0;
    }
    D3D_SHADER_MACRO defines[] = { { "SMAA_HLSL_4_1", "1" }, { kPreset[q], "1" }, { NULL, NULL } };
    DWORD t0 = GetTickCount();
    for (int i = 0; i < 6; i++)
    {
        ID3DBlob* errors = NULL;
        HRESULT hr = compile(kSmaaSource, kSmaaSourceSize, "SMAA.hlsl", defines, NULL, kEntry[i],
                             (i % 2 == 0) ? "vs_4_1" : "ps_4_1", D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &p.code[i], &errors);
        if (FAILED(hr) || !p.code[i])
        {
            char msg[700] = "";
            if (errors) { _snprintf(msg, sizeof(msg) - 1, "%.*s", (int)errors->GetBufferSize(), (const char*)errors->GetBufferPointer()); msg[sizeof(msg) - 1] = 0; }
            Status("can't make SMAA %s: %s didn't compile (0x%08lx) %s", kQualityName[q], kEntry[i], (unsigned long)hr, msg);
            SafeRelease(errors);
            for (int j = 0; j < 6; j++) SafeRelease(p.code[j]);
            InterlockedExchange(&p.state, kFailed);
            return 0;
        }
        SafeRelease(errors);
    }
    Status("SMAA %s compiled in %lu ms", kQualityName[q], (unsigned long)(GetTickCount() - t0));
    InterlockedExchange(&p.state, kCompiled);
    return 0;
}

static void WantQuality(int q)
{
    if (q < 0 || q >= kQualities) return;
    if (InterlockedCompareExchange(&g_prog[q].state, kCompiling, kNone) == kNone)
    {
        HANDLE t = CreateThread(NULL, 0, CompileThread, (LPVOID)(INT_PTR)q, 0, NULL);
        if (t) CloseHandle(t);
        else InterlockedExchange(&g_prog[q].state, kFailed);
    }
}

// ---------------------------------------------------------------- Direct3D objects (render thread only)

static ID3D11Device* g_dev;
static ID3D11DeviceContext* g_ctx;
static ID3D11ShaderResourceView *g_areaSrv, *g_searchSrv;
static ID3D11SamplerState *g_linear, *g_point;
static ID3D11Buffer* g_cb;
static ID3D11BlendState* g_blend;
static ID3D11DepthStencilState* g_depth;
static ID3D11RasterizerState* g_raster;
static bool g_sharedOk, g_sharedTried;

static bool MakeShared()
{
    if (g_sharedTried) return g_sharedOk;
    g_sharedTried = true;
    HRESULT hr;
    {
        D3D11_TEXTURE2D_DESC d; ZeroMemory(&d, sizeof(d));
        d.Width = AREATEX_WIDTH; d.Height = AREATEX_HEIGHT; d.MipLevels = 1; d.ArraySize = 1;
        d.Format = DXGI_FORMAT_R8G8_UNORM; d.SampleDesc.Count = 1; d.Usage = D3D11_USAGE_IMMUTABLE; d.BindFlags = D3D11_BIND_SHADER_RESOURCE;
        D3D11_SUBRESOURCE_DATA s = { areaTexBytes, AREATEX_PITCH, 0 };
        ID3D11Texture2D* t = NULL;
        hr = g_dev->CreateTexture2D(&d, &s, &t);
        if (SUCCEEDED(hr)) { hr = g_dev->CreateShaderResourceView(t, NULL, &g_areaSrv); t->Release(); }
        if (FAILED(hr)) { Status("can't make SMAA's area texture (0x%08lx)", (unsigned long)hr); return false; }
    }
    {
        D3D11_TEXTURE2D_DESC d; ZeroMemory(&d, sizeof(d));
        d.Width = SEARCHTEX_WIDTH; d.Height = SEARCHTEX_HEIGHT; d.MipLevels = 1; d.ArraySize = 1;
        d.Format = DXGI_FORMAT_R8_UNORM; d.SampleDesc.Count = 1; d.Usage = D3D11_USAGE_IMMUTABLE; d.BindFlags = D3D11_BIND_SHADER_RESOURCE;
        D3D11_SUBRESOURCE_DATA s = { searchTexBytes, SEARCHTEX_PITCH, 0 };
        ID3D11Texture2D* t = NULL;
        hr = g_dev->CreateTexture2D(&d, &s, &t);
        if (SUCCEEDED(hr)) { hr = g_dev->CreateShaderResourceView(t, NULL, &g_searchSrv); t->Release(); }
        if (FAILED(hr)) { Status("can't make SMAA's search texture (0x%08lx)", (unsigned long)hr); return false; }
    }
    {
        D3D11_SAMPLER_DESC s; ZeroMemory(&s, sizeof(s));
        s.AddressU = s.AddressV = s.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
        s.MaxLOD = D3D11_FLOAT32_MAX; s.ComparisonFunc = D3D11_COMPARISON_NEVER;
        s.Filter = D3D11_FILTER_MIN_MAG_LINEAR_MIP_POINT;
        hr = g_dev->CreateSamplerState(&s, &g_linear);
        if (SUCCEEDED(hr)) { s.Filter = D3D11_FILTER_MIN_MAG_MIP_POINT; hr = g_dev->CreateSamplerState(&s, &g_point); }
        if (FAILED(hr)) { Status("can't make SMAA's samplers (0x%08lx)", (unsigned long)hr); return false; }
    }
    {
        D3D11_BUFFER_DESC b; ZeroMemory(&b, sizeof(b));
        b.ByteWidth = 16; b.Usage = D3D11_USAGE_DYNAMIC; b.BindFlags = D3D11_BIND_CONSTANT_BUFFER; b.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
        hr = g_dev->CreateBuffer(&b, NULL, &g_cb);
        if (FAILED(hr)) { Status("can't make SMAA's constants (0x%08lx)", (unsigned long)hr); return false; }
    }
    {
        D3D11_BLEND_DESC b; ZeroMemory(&b, sizeof(b));
        b.RenderTarget[0].BlendEnable = FALSE; b.RenderTarget[0].RenderTargetWriteMask = D3D11_COLOR_WRITE_ENABLE_ALL;
        D3D11_DEPTH_STENCIL_DESC d; ZeroMemory(&d, sizeof(d));
        d.DepthEnable = FALSE; d.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ZERO; d.DepthFunc = D3D11_COMPARISON_ALWAYS; d.StencilEnable = FALSE;
        D3D11_RASTERIZER_DESC r; ZeroMemory(&r, sizeof(r));
        r.FillMode = D3D11_FILL_SOLID; r.CullMode = D3D11_CULL_NONE; r.DepthClipEnable = TRUE;
        hr = g_dev->CreateBlendState(&b, &g_blend);
        if (SUCCEEDED(hr)) hr = g_dev->CreateDepthStencilState(&d, &g_depth);
        if (SUCCEEDED(hr)) hr = g_dev->CreateRasterizerState(&r, &g_raster);
        if (FAILED(hr)) { Status("can't make SMAA's render states (0x%08lx)", (unsigned long)hr); return false; }
    }
    g_sharedOk = true;
    return true;
}

static Programs* Ready(int q)
{
    if (q < 0 || q >= kQualities) return NULL;
    Programs& p = g_prog[q];
    LONG st = p.state;
    if (st == kMade) return &p;
    if (st != kCompiled) return NULL;
    HRESULT hr = S_OK;
    for (int i = 0; i < 3 && SUCCEEDED(hr); i++)
    {
        hr = g_dev->CreateVertexShader(p.code[i * 2]->GetBufferPointer(), p.code[i * 2]->GetBufferSize(), NULL, &p.vs[i]);
        if (SUCCEEDED(hr)) hr = g_dev->CreatePixelShader(p.code[i * 2 + 1]->GetBufferPointer(), p.code[i * 2 + 1]->GetBufferSize(), NULL, &p.ps[i]);
    }
    if (FAILED(hr))
    {
        Status("can't make SMAA %s's shaders on this card (0x%08lx)", kQualityName[q], (unsigned long)hr);
        for (int i = 0; i < 3; i++) { SafeRelease(p.vs[i]); SafeRelease(p.ps[i]); }
        InterlockedExchange(&p.state, kFailed);
        return NULL;
    }
    InterlockedExchange(&p.state, kMade);
    return &p;
}

// ---------------------------------------------------------------- per-slot textures and views (render thread only)

struct Views
{
    ID3D11Texture2D *in, *out;
    int w, h;
    bool ok;
    ID3D11ShaderResourceView *inGamma, *inLinear;
    ID3D11RenderTargetView* outRtv;
    ID3D11Texture2D *edges, *blend;
    ID3D11RenderTargetView *edgesRtv, *blendRtv;
    ID3D11ShaderResourceView *edgesSrv, *blendSrv;
    char how[160];
};
static Views g_views[kSlots];

static void DropViews(Views& v)
{
    SafeRelease(v.inGamma); SafeRelease(v.inLinear); SafeRelease(v.outRtv);
    SafeRelease(v.edgesRtv); SafeRelease(v.blendRtv); SafeRelease(v.edgesSrv); SafeRelease(v.blendSrv);
    SafeRelease(v.edges); SafeRelease(v.blend);
    SafeRelease(v.in); SafeRelease(v.out);
    v.ok = false; v.w = v.h = 0;
}

// the formats to read the picture with: plain values for the edges (luma edges want gamma-encoded values), decoded
// values for the blend (it averages light), and the matching one to write the result
static void Formats(DXGI_FORMAT f, DXGI_FORMAT* gamma, DXGI_FORMAT* linear, const char** how)
{
    switch (f)
    {
        case DXGI_FORMAT_R8G8B8A8_TYPELESS: *gamma = DXGI_FORMAT_R8G8B8A8_UNORM; *linear = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; *how = "RGBA8 sRGB, edges on gamma values"; return;
        case DXGI_FORMAT_B8G8R8A8_TYPELESS: *gamma = DXGI_FORMAT_B8G8R8A8_UNORM; *linear = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB; *how = "BGRA8 sRGB, edges on gamma values"; return;
        case DXGI_FORMAT_R8G8B8A8_UNORM_SRGB: *gamma = *linear = f; *how = "RGBA8 sRGB only, edges on linear values"; return;
        case DXGI_FORMAT_B8G8R8A8_UNORM_SRGB: *gamma = *linear = f; *how = "BGRA8 sRGB only, edges on linear values"; return;
        case DXGI_FORMAT_R8G8B8A8_UNORM: *gamma = *linear = f; *how = "RGBA8"; return;
        case DXGI_FORMAT_B8G8R8A8_UNORM: *gamma = *linear = f; *how = "BGRA8"; return;
        default: *gamma = *linear = f; *how = "other format"; return;
    }
}

static ID3D11ShaderResourceView* Srv(ID3D11Texture2D* t, DXGI_FORMAT f)
{
    D3D11_SHADER_RESOURCE_VIEW_DESC d; ZeroMemory(&d, sizeof(d));
    d.Format = f; d.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2D; d.Texture2D.MipLevels = 1;
    ID3D11ShaderResourceView* v = NULL;
    return SUCCEEDED(g_dev->CreateShaderResourceView(t, &d, &v)) ? v : NULL;
}

static ID3D11RenderTargetView* Rtv(ID3D11Texture2D* t, DXGI_FORMAT f)
{
    D3D11_RENDER_TARGET_VIEW_DESC d; ZeroMemory(&d, sizeof(d));
    d.Format = f; d.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2D;
    ID3D11RenderTargetView* v = NULL;
    return SUCCEEDED(g_dev->CreateRenderTargetView(t, &d, &v)) ? v : NULL;
}

static bool Scratch(int w, int h, DXGI_FORMAT f, ID3D11Texture2D** t, ID3D11RenderTargetView** rtv, ID3D11ShaderResourceView** srv)
{
    D3D11_TEXTURE2D_DESC d; ZeroMemory(&d, sizeof(d));
    d.Width = w; d.Height = h; d.MipLevels = 1; d.ArraySize = 1; d.Format = f; d.SampleDesc.Count = 1;
    d.Usage = D3D11_USAGE_DEFAULT; d.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
    if (FAILED(g_dev->CreateTexture2D(&d, NULL, t))) return false;
    *rtv = Rtv(*t, f); *srv = Srv(*t, f);
    return *rtv && *srv;
}

static Views* ViewsFor(int slot, ID3D11Texture2D* in, ID3D11Texture2D* out)
{
    Views& v = g_views[slot];
    if (v.in == in && v.out == out) return v.ok ? &v : NULL;
    DropViews(v);
    v.in = in; in->AddRef();
    v.out = out; out->AddRef();
    D3D11_TEXTURE2D_DESC di, dout;
    in->GetDesc(&di); out->GetDesc(&dout);
    v.w = (int)di.Width; v.h = (int)di.Height;
    if (dout.Width != di.Width || dout.Height != di.Height || di.SampleDesc.Count != 1)
    {
        Status("SMAA: the textures don't match (%ux%u, %ux%u, %u samples)", di.Width, di.Height, dout.Width, dout.Height, di.SampleDesc.Count);
        return NULL;
    }
    DXGI_FORMAT gamma, linear, og, ol;
    const char *how, *howOut;
    Formats(di.Format, &gamma, &linear, &how);
    Formats(dout.Format, &og, &ol, &howOut);
    v.inGamma = Srv(in, gamma);
    v.inLinear = Srv(in, linear);
    v.outRtv = Rtv(out, ol);
    bool ok = v.inGamma && v.inLinear && v.outRtv
              && Scratch(v.w, v.h, DXGI_FORMAT_R8G8_UNORM, &v.edges, &v.edgesRtv, &v.edgesSrv)
              && Scratch(v.w, v.h, DXGI_FORMAT_R8G8B8A8_UNORM, &v.blend, &v.blendRtv, &v.blendSrv);
    _snprintf(v.how, sizeof(v.how) - 1, "%dx%d, %s (format %d)", v.w, v.h, how, (int)di.Format);
    v.how[sizeof(v.how) - 1] = 0;
    if (!ok) { Status("SMAA: can't make its views for %s", v.how); return NULL; }
    v.ok = true;
    return &v;
}

// ---------------------------------------------------------------- saving and putting back Direct3D state

struct Saved
{
    ID3D11RenderTargetView* rtv[D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT];
    ID3D11DepthStencilView* dsv;
    UINT nvp, nsc;
    D3D11_VIEWPORT vp[D3D11_VIEWPORT_AND_SCISSORRECT_OBJECT_COUNT_PER_PIPELINE];
    D3D11_RECT sc[D3D11_VIEWPORT_AND_SCISSORRECT_OBJECT_COUNT_PER_PIPELINE];
    ID3D11RasterizerState* rs;
    ID3D11BlendState* bs; FLOAT bf[4]; UINT sm;
    ID3D11DepthStencilState* ds; UINT sref;
    ID3D11InputLayout* il; D3D11_PRIMITIVE_TOPOLOGY topo;
    ID3D11Buffer* vb; UINT stride, offset;
    ID3D11Buffer* ib; DXGI_FORMAT ibf; UINT ibo;
    ID3D11VertexShader* vs; ID3D11PixelShader* ps; ID3D11GeometryShader* gs; ID3D11HullShader* hs; ID3D11DomainShader* dsh;
    ID3D11Buffer *vscb, *pscb;
    ID3D11ShaderResourceView* srv[3];
    ID3D11SamplerState* smp[2];
};

static void Save(Saved& s)
{
    ZeroMemory(&s, sizeof(s));
    g_ctx->OMGetRenderTargets(D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT, s.rtv, &s.dsv);
    s.nvp = D3D11_VIEWPORT_AND_SCISSORRECT_OBJECT_COUNT_PER_PIPELINE; g_ctx->RSGetViewports(&s.nvp, NULL);
    if (s.nvp) g_ctx->RSGetViewports(&s.nvp, s.vp);
    s.nsc = D3D11_VIEWPORT_AND_SCISSORRECT_OBJECT_COUNT_PER_PIPELINE; g_ctx->RSGetScissorRects(&s.nsc, NULL);
    if (s.nsc) g_ctx->RSGetScissorRects(&s.nsc, s.sc);
    g_ctx->RSGetState(&s.rs);
    g_ctx->OMGetBlendState(&s.bs, s.bf, &s.sm);
    g_ctx->OMGetDepthStencilState(&s.ds, &s.sref);
    g_ctx->IAGetInputLayout(&s.il);
    g_ctx->IAGetPrimitiveTopology(&s.topo);
    g_ctx->IAGetVertexBuffers(0, 1, &s.vb, &s.stride, &s.offset);
    g_ctx->IAGetIndexBuffer(&s.ib, &s.ibf, &s.ibo);
    g_ctx->VSGetShader(&s.vs, NULL, NULL);
    g_ctx->PSGetShader(&s.ps, NULL, NULL);
    g_ctx->GSGetShader(&s.gs, NULL, NULL);
    g_ctx->HSGetShader(&s.hs, NULL, NULL);
    g_ctx->DSGetShader(&s.dsh, NULL, NULL);
    g_ctx->VSGetConstantBuffers(0, 1, &s.vscb);
    g_ctx->PSGetConstantBuffers(0, 1, &s.pscb);
    g_ctx->PSGetShaderResources(0, 3, s.srv);
    g_ctx->PSGetSamplers(0, 2, s.smp);
}

static void Restore(Saved& s)
{
    ID3D11ShaderResourceView* none[3] = { NULL, NULL, NULL };
    g_ctx->PSSetShaderResources(0, 3, none);
    g_ctx->OMSetRenderTargets(D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT, s.rtv, s.dsv);
    g_ctx->RSSetViewports(s.nvp, s.vp);
    g_ctx->RSSetScissorRects(s.nsc, s.sc);
    g_ctx->RSSetState(s.rs);
    g_ctx->OMSetBlendState(s.bs, s.bf, s.sm);
    g_ctx->OMSetDepthStencilState(s.ds, s.sref);
    g_ctx->IASetInputLayout(s.il);
    g_ctx->IASetPrimitiveTopology(s.topo);
    g_ctx->IASetVertexBuffers(0, 1, &s.vb, &s.stride, &s.offset);
    g_ctx->IASetIndexBuffer(s.ib, s.ibf, s.ibo);
    g_ctx->VSSetShader(s.vs, NULL, 0);
    g_ctx->PSSetShader(s.ps, NULL, 0);
    g_ctx->GSSetShader(s.gs, NULL, 0);
    g_ctx->HSSetShader(s.hs, NULL, 0);
    g_ctx->DSSetShader(s.dsh, NULL, 0);
    g_ctx->VSSetConstantBuffers(0, 1, &s.vscb);
    g_ctx->PSSetConstantBuffers(0, 1, &s.pscb);
    g_ctx->PSSetShaderResources(0, 3, s.srv);
    g_ctx->PSSetSamplers(0, 2, s.smp);
    for (int i = 0; i < D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT; i++) SafeRelease(s.rtv[i]);
    SafeRelease(s.dsv); SafeRelease(s.rs); SafeRelease(s.bs); SafeRelease(s.ds); SafeRelease(s.il);
    SafeRelease(s.vb); SafeRelease(s.ib); SafeRelease(s.vs); SafeRelease(s.ps); SafeRelease(s.gs); SafeRelease(s.hs); SafeRelease(s.dsh);
    SafeRelease(s.vscb); SafeRelease(s.pscb);
    for (int i = 0; i < 3; i++) SafeRelease(s.srv[i]);
    for (int i = 0; i < 2; i++) SafeRelease(s.smp[i]);
}

// ---------------------------------------------------------------- the passes

static void Pass(ID3D11RenderTargetView* target, bool clear, ID3D11VertexShader* vs, ID3D11PixelShader* ps,
                 ID3D11ShaderResourceView* t0, ID3D11ShaderResourceView* t1, ID3D11ShaderResourceView* t2)
{
    ID3D11ShaderResourceView* none[3] = { NULL, NULL, NULL };
    g_ctx->PSSetShaderResources(0, 3, none);              // nothing read is still bound when its texture becomes the target
    if (clear) { const FLOAT zero[4] = { 0, 0, 0, 0 }; g_ctx->ClearRenderTargetView(target, zero); }
    g_ctx->OMSetRenderTargets(1, &target, NULL);
    ID3D11ShaderResourceView* srv[3] = { t0, t1, t2 };
    g_ctx->PSSetShaderResources(0, 3, srv);
    g_ctx->VSSetShader(vs, NULL, 0);
    g_ctx->PSSetShader(ps, NULL, 0);
    g_ctx->Draw(3, 0);
}

static void Run(Views& v, Programs& p)
{
    Saved s;
    Save(s);
    D3D11_MAPPED_SUBRESOURCE m;
    if (SUCCEEDED(g_ctx->Map(g_cb, 0, D3D11_MAP_WRITE_DISCARD, 0, &m)))
    {
        float* f = (float*)m.pData;
        f[0] = 1.0f / v.w; f[1] = 1.0f / v.h; f[2] = (float)v.w; f[3] = (float)v.h;
        g_ctx->Unmap(g_cb, 0);
    }
    ID3D11Buffer* noBuffer = NULL; UINT zero = 0;
    g_ctx->IASetInputLayout(NULL);
    g_ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    g_ctx->IASetVertexBuffers(0, 1, &noBuffer, &zero, &zero);
    g_ctx->GSSetShader(NULL, NULL, 0); g_ctx->HSSetShader(NULL, NULL, 0); g_ctx->DSSetShader(NULL, NULL, 0);
    g_ctx->RSSetState(g_raster);
    const FLOAT factor[4] = { 0, 0, 0, 0 };
    g_ctx->OMSetBlendState(g_blend, factor, 0xffffffff);
    g_ctx->OMSetDepthStencilState(g_depth, 0);
    D3D11_VIEWPORT vp = { 0.0f, 0.0f, (FLOAT)v.w, (FLOAT)v.h, 0.0f, 1.0f };
    g_ctx->RSSetViewports(1, &vp);
    g_ctx->RSSetScissorRects(0, NULL);
    g_ctx->VSSetConstantBuffers(0, 1, &g_cb);
    g_ctx->PSSetConstantBuffers(0, 1, &g_cb);
    ID3D11SamplerState* smp[2] = { g_linear, g_point };
    g_ctx->PSSetSamplers(0, 2, smp);

    Pass(v.edgesRtv, true, p.vs[0], p.ps[0], v.inGamma, NULL, NULL);
    Pass(v.blendRtv, true, p.vs[1], p.ps[1], v.edgesSrv, g_areaSrv, g_searchSrv);
    Pass(v.outRtv, false, p.vs[2], p.ps[2], v.inLinear, v.blendSrv, NULL);

    Restore(s);
}

static void __stdcall OnEvent(int eventId)
{
    int slot = eventId - kEventBase;
    if (slot < 0 || slot >= kSlots || !g_lockMade) return;
    Slot sl;
    EnterCriticalSection(&g_lock);
    sl = g_slots[slot];
    LeaveCriticalSection(&g_lock);
    if (!sl.in || !sl.out) return;
    ID3D11Texture2D* in = (ID3D11Texture2D*)sl.in;
    ID3D11Texture2D* out = (ID3D11Texture2D*)sl.out;
    if (!g_dev)
    {
        in->GetDevice(&g_dev);
        if (!g_dev) return;
        g_dev->GetImmediateContext(&g_ctx);
    }
    Views* v = ViewsFor(slot, in, out);
    Programs* p = (MakeShared() && v) ? Ready(sl.quality) : NULL;
    if (!v || !p)
    {
        // not ready yet (or not possible): the picture goes through as it is
        D3D11_TEXTURE2D_DESC di, dout;
        in->GetDesc(&di); out->GetDesc(&dout);
        if (di.Width == dout.Width && di.Height == dout.Height && di.Format == dout.Format) g_ctx->CopyResource(out, in);
        InterlockedIncrement(&g_copies);
        return;
    }
    Run(*v, *p);
    if (InterlockedIncrement(&g_runs) == 1) Status("SMAA %s running: %s", kQualityName[sl.quality], v->how);
}

// ---------------------------------------------------------------- exports (cdecl)

DSR_EXPORT int dsr_smaa_version() { return kVersion; }
DSR_EXPORT int dsr_smaa_event_base() { return kEventBase; }
DSR_EXPORT void* dsr_smaa_event_func() { return (void*)&OnEvent; }

/// The textures (their ID3D11Texture2D pointers) for slot's next event, and the quality (0 Low .. 3 Ultra). A null
/// texture turns the slot off.
DSR_EXPORT void dsr_smaa_set(int slot, void* in, void* out, int quality)
{
    if (slot < 0 || slot >= kSlots || !g_lockMade) return;
    if (quality < 0) quality = 0;
    if (quality >= kQualities) quality = kQualities - 1;
    WantQuality(quality);
    EnterCriticalSection(&g_lock);
    g_slots[slot].in = in; g_slots[slot].out = out; g_slots[slot].quality = quality;
    LeaveCriticalSection(&g_lock);
}

/// 0 not asked for, 1 compiling, 2 compiled, 3 failed, 4 in use
DSR_EXPORT int dsr_smaa_quality_state(int quality) { return quality >= 0 && quality < kQualities ? (int)g_prog[quality].state : -1; }
DSR_EXPORT int dsr_smaa_runs() { return (int)g_runs; }
DSR_EXPORT int dsr_smaa_copies() { return (int)g_copies; }

DSR_EXPORT int dsr_smaa_status(char* buf, int cap)
{
    if (!buf || cap <= 0 || !g_lockMade) return 0;
    EnterCriticalSection(&g_lock);
    int n = (int)strlen(g_status);
    if (n >= cap) n = cap - 1;
    memcpy(buf, g_status, n);
    buf[n] = 0;
    LeaveCriticalSection(&g_lock);
    return n;
}

BOOL WINAPI DllMain(HINSTANCE, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH && !g_lockMade) { InitializeCriticalSection(&g_lock); g_lockMade = true; }
    return TRUE;
}
