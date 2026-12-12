#!/usr/bin/env python3
"""Decksplash Revived 1.9.24: writes smaa_embed.h for dsr_smaa.cpp - the SMAA reference shader (SMAA.hlsl, with its two
samplers given fixed registers) followed by smaa_wrap.hlsl, as one C string; and the area / search textures from the
reference's AreaTex.h / SearchTex.h (included as they are).
Usage: python3 make_embed.py <folder with SMAA.hlsl> <out folder>"""
import os, sys

src, out = sys.argv[1], sys.argv[2]
here = os.path.dirname(os.path.abspath(__file__))
smaa = open(os.path.join(src, "SMAA.hlsl"), encoding="latin-1").read()  # its comments have a few latin-1 bytes
old = ("SamplerState LinearSampler { Filter = MIN_MAG_LINEAR_MIP_POINT; AddressU = Clamp; AddressV = Clamp; };\n"
       "SamplerState PointSampler { Filter = MIN_MAG_MIP_POINT; AddressU = Clamp; AddressV = Clamp; };\n")
assert smaa.count(old) == 1, "SMAA.hlsl's sampler lines changed"
smaa = smaa.replace(old, "SamplerState LinearSampler : register(s0);\nSamplerState PointSampler : register(s1);\n")
wrap = open(os.path.join(here, "smaa_wrap.hlsl"), encoding="utf-8").read()
head = "cbuffer DsrSmaa : register(b0) { float4 DsrRtMetrics; };\n#define SMAA_RT_METRICS DsrRtMetrics\n"
text = head + smaa + "\n" + wrap
data = text.encode("ascii", "replace")   # the few non-ASCII bytes are in comments
with open(os.path.join(out, "smaa_embed.h"), "w") as f:
    f.write("// made by make_embed.py from SMAA.hlsl (MIT licence, see LICENSE-SMAA.txt) and smaa_wrap.hlsl - don't edit\n")
    f.write("static const unsigned int kSmaaSourceSize = %d;\n" % len(data))
    f.write("static const char kSmaaSource[] = {\n")
    for i in range(0, len(data), 24):
        f.write("  " + ",".join(str(b) for b in data[i:i + 24]) + ",\n")
    f.write("  0 };\n")
print("smaa_embed.h:", len(data), "bytes of shader source")
