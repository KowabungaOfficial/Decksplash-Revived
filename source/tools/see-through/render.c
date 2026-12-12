// See-through check: from places a player rides, cast rays; a ray whose first hit is the BACK of a one-sided
// triangle shows a hole (the game culls back faces, so the player sees through it). Also counts downward rays
// that hit nothing (gaps into the void). Usage: see <dir> <map index> <viewpoints> <rays per viewpoint>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
typedef struct { float x, y, z; } v3;
static v3 V(float x, float y, float z) { v3 r = { x, y, z }; return r; }
static v3 sub(v3 a, v3 b) { return V(a.x - b.x, a.y - b.y, a.z - b.z); }
static v3 add(v3 a, v3 b) { return V(a.x + b.x, a.y + b.y, a.z + b.z); }
static v3 mul(v3 a, float s) { return V(a.x * s, a.y * s, a.z * s); }
static float dot(v3 a, v3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static v3 cross(v3 a, v3 b) { return V(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
static float len(v3 a) { return sqrtf(dot(a, a)); }
typedef struct { v3 a, b, c, n; int slot, kind; } tri;
static tri *T; static int NT; static int *idx;
typedef struct { float mn[3], mx[3]; int left, right, start, count; } node;
static node *N; static int NN;
static float cen(int i, int ax) { tri *t = &T[i]; float a[3] = { t->a.x, t->a.y, t->a.z }, b[3] = { t->b.x, t->b.y, t->b.z }, c[3] = { t->c.x, t->c.y, t->c.z }; return (a[ax] + b[ax] + c[ax]) / 3; }
static void bounds(int s, int n, float *mn, float *mx) {
  for (int k = 0; k < 3; k++) { mn[k] = 1e30f; mx[k] = -1e30f; }
  for (int i = s; i < s + n; i++) { tri *t = &T[idx[i]]; v3 p[3] = { t->a, t->b, t->c };
    for (int j = 0; j < 3; j++) { float q[3] = { p[j].x, p[j].y, p[j].z }; for (int k = 0; k < 3; k++) { if (q[k] < mn[k]) mn[k] = q[k]; if (q[k] > mx[k]) mx[k] = q[k]; } } }
}
static int sax; static int cmpc(const void *a, const void *b) { float x = cen(*(int *)a, sax), y = cen(*(int *)b, sax); return x < y ? -1 : x > y; }
static int build(int s, int n) {
  int me = NN++; node *nd = &N[me]; bounds(s, n, nd->mn, nd->mx); nd->start = s; nd->count = n; nd->left = nd->right = -1;
  if (n <= 4) return me;
  float ext[3]; for (int k = 0; k < 3; k++) ext[k] = nd->mx[k] - nd->mn[k];
  sax = ext[0] > ext[1] ? (ext[0] > ext[2] ? 0 : 2) : (ext[1] > ext[2] ? 1 : 2);
  qsort(idx + s, n, sizeof(int), cmpc);
  int h = n / 2; int l = build(s, h); int r = build(s + h, n - h);
  N[me].left = l; N[me].right = r; N[me].count = 0; return me;
}
static int boxhit(node *nd, v3 o, v3 inv, float tmax) {
  float t0 = 0, t1 = tmax, oo[3] = { o.x, o.y, o.z }, ii[3] = { inv.x, inv.y, inv.z };
  for (int k = 0; k < 3; k++) { float a = (nd->mn[k] - oo[k]) * ii[k], b = (nd->mx[k] - oo[k]) * ii[k]; if (a > b) { float t = a; a = b; b = t; } if (a > t0) t0 = a; if (b < t1) t1 = b; if (t0 > t1) return 0; }
  return 1;
}
static int trace(v3 o, v3 d, float tmax, float *th) {
  // nearest hit; a back face with a front face at the same distance (a two-sided surface) counts as the front
  v3 inv = V(1 / d.x, 1 / d.y, 1 / d.z); int st[128], sp = 0, best = -1, bestF = -1; float bt = tmax, btF = tmax; st[sp++] = 0;
  while (sp) { node *nd = &N[st[--sp]]; if (!boxhit(nd, o, inv, bt + 3e-3f)) continue;
    if (nd->count) { for (int i = nd->start; i < nd->start + nd->count; i++) { tri *t = &T[idx[i]]; if (t->kind == 2) continue;
        v3 e1 = sub(t->b, t->a), e2 = sub(t->c, t->a), p = cross(d, e2); float det = dot(e1, p); if (fabsf(det) < 1e-9f) continue;
        float id = 1 / det; v3 s = sub(o, t->a); float u = dot(s, p) * id; if (u < 0 || u > 1) continue; v3 q = cross(s, e1); float v = dot(d, q) * id; if (v < 0 || u + v > 1) continue;
        float tt = dot(e2, q) * id; if (tt <= 1e-4f || tt > bt + 3e-3f) continue;
        if (dot(t->n, d) <= 0) { if (tt < btF) { btF = tt; bestF = idx[i]; } }
        if (tt < bt) { bt = tt; best = idx[i]; } } }
    else { st[sp++] = nd->left; st[sp++] = nd->right; } }
  if (best >= 0 && dot(T[best].n, d) > 0 && bestF >= 0 && btF - bt < 2e-3f) { *th = btF; return bestF; }
  *th = bt; return best;
}
static unsigned long long rs = 88172645463325252ULL; static double rnd(void) { rs ^= rs << 13; rs ^= rs >> 7; rs ^= rs << 17; return (rs >> 11) * (1.0 / 9007199254740992.0); }

// render <dir> <map> ox oy oz tx ty tz out.png-base [fov] : shaded view, back faces (holes) in magenta
#include <stdint.h>
int main(int argc, char **argv) {
  char fn[512]; int mi = atoi(argv[2]);
  sprintf(fn, "%s/%d.tri", argv[1], mi); FILE *f = fopen(fn, "rb"); if (fread(&NT, 4, 1, f) != 1) return 1; T = malloc(sizeof(tri) * NT); idx = malloc(sizeof(int) * NT);
  for (int i = 0; i < NT; i++) { float p[9]; if (fread(p, 4, 9, f) != 9) return 1; if (fread(&T[i].slot, 4, 1, f) != 1) return 1; if (fread(&T[i].kind, 4, 1, f) != 1) return 1; T[i].a = V(p[0], p[1], p[2]); T[i].b = V(p[3], p[4], p[5]); T[i].c = V(p[6], p[7], p[8]);
    v3 n = cross(sub(T[i].b, T[i].a), sub(T[i].c, T[i].a)); float l = len(n); T[i].n = l > 0 ? mul(n, 1 / l) : V(0, 0, 0); idx[i] = i; }
  fclose(f); N = malloc(sizeof(node) * 2 * NT + 16); build(0, NT);
  v3 o = V(atof(argv[3]), atof(argv[4]), atof(argv[5])), tg = V(atof(argv[6]), atof(argv[7]), atof(argv[8]));
  float fov = argc > 10 ? atof(argv[10]) : 60; int W = 480, H = 320;
  v3 fw = sub(tg, o); fw = mul(fw, 1 / len(fw)); v3 rt = cross(fw, V(0, 1, 0)); if (len(rt) < 1e-3) rt = V(1, 0, 0); rt = mul(rt, 1 / len(rt)); v3 up = cross(rt, fw);
  float th = tanf(fov * 0.5f * 3.14159f / 180);
  sprintf(fn, "%s.ppm", argv[9]); FILE *o2 = fopen(fn, "wb"); fprintf(o2, "P6 %d %d 255\n", W, H);
  v3 L = V(0.4f, 0.8f, 0.3f); L = mul(L, 1 / len(L));
  for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
    float u = (2 * (x + 0.5f) / W - 1) * th * W / H, v = (1 - 2 * (y + 0.5f) / H) * th;
    v3 d = add(fw, add(mul(rt, u), mul(up, v))); d = mul(d, 1 / len(d)); float t; int h = trace(o, d, 400, &t);
    unsigned char c[3];
    if (h < 0) { c[0] = 120; c[1] = 170; c[2] = 230; if (d.y < 0) { c[0] = 20; c[1] = 20; c[2] = 20; } }
    else if (dot(T[h].n, d) > 0) { c[0] = 255; c[1] = 0; c[2] = 255; }
    else { unsigned hs = T[h].slot * 2654435761u; float sh = 0.35f + 0.65f * fmaxf(0, dot(T[h].n, L)); float fog = expf(-t / 120);
      for (int k = 0; k < 3; k++) { float base = 90 + ((hs >> (k * 8)) & 0xFF) * 0.55f; c[k] = (unsigned char)fminf(255, base * sh * fog + 150 * (1 - fog)); } }
    fwrite(c, 1, 3, o2);
  }
  fclose(o2); return 0;
}
