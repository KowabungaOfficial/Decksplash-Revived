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
typedef struct { v3 a, b, c; float area; } ptri;
int main(int argc, char **argv) {
  char fn[512]; int mi = atoi(argv[2]), NV = atoi(argv[3]), NR = atoi(argv[4]); float flip = argc > 5 ? atof(argv[5]) : 1;
  sprintf(fn, "%s/%d.tri", argv[1], mi); FILE *f = fopen(fn, "rb"); fread(&NT, 4, 1, f); T = malloc(sizeof(tri) * NT); idx = malloc(sizeof(int) * NT);
  for (int i = 0; i < NT; i++) { float p[9]; fread(p, 4, 9, f); fread(&T[i].slot, 4, 1, f); fread(&T[i].kind, 4, 1, f); T[i].a = V(p[0], p[1], p[2]); T[i].b = V(p[3], p[4], p[5]); T[i].c = V(p[6], p[7], p[8]);
    v3 n = cross(sub(T[i].b, T[i].a), sub(T[i].c, T[i].a)); float l = len(n); T[i].n = l > 0 ? mul(n, flip / l) : V(0, 0, 0); idx[i] = i; }
  fclose(f);
  N = malloc(sizeof(node) * 2 * NT + 16); build(0, NT);
  // slots
  char slots[256][64]; int ns = 0; sprintf(fn, "%s/%d.slots", argv[1], mi); f = fopen(fn, "r"); while (ns < 256 && fgets(slots[ns], 64, f)) { slots[ns][strcspn(slots[ns], "\n")] = 0; ns++; } fclose(f);
  // riding surfaces
  sprintf(fn, "%s/%d.view", argv[1], mi); f = fopen(fn, "r"); ptri *P = malloc(sizeof(ptri) * 400000); int np = 0; double tot = 0; v3 extra[20000]; int ne = 0; char line[512];
  while (fgets(line, 512, f)) { if (line[0] == 'P') { ptri *q = &P[np]; sscanf(line + 2, "%f %f %f %f %f %f %f %f %f %f", &q->a.x, &q->a.y, &q->a.z, &q->b.x, &q->b.y, &q->b.z, &q->c.x, &q->c.y, &q->c.z, &q->area); tot += q->area; np++; }
    else if (ne < 20000) { float x, y, z; sscanf(line + 2, "%f %f %f", &x, &y, &z); extra[ne++] = V(x, y, z); } }
  fclose(f);
  int *hits = calloc(NT, sizeof(int)), *hitvp = calloc(NT, sizeof(int)); int *lastvp = malloc(sizeof(int) * NT); for (int i = 0; i < NT; i++) lastvp[i] = -1;
  float *mind = malloc(sizeof(float) * NT); v3 *seenFrom = malloc(sizeof(v3) * NT); for (int i = 0; i < NT; i++) mind[i] = 1e9f;
  long rays = 0, back = 0, front = 0, voidDown = 0, kept = 0, skipped = 0;
  FILE *vo = NULL; sprintf(fn, "%s/%d.void", argv[1], mi); vo = fopen(fn, "w");
  for (int vi = 0; vi < NV + ne; vi++) {
    v3 base;
    if (vi < NV) { double r = rnd() * tot, acc = 0; int k = 0; for (; k < np - 1; k++) { acc += P[k].area; if (acc >= r) break; }
      float u = rnd(), v = rnd(); if (u + v > 1) { u = 1 - u; v = 1 - v; } base = add(P[k].a, add(mul(sub(P[k].b, P[k].a), u), mul(sub(P[k].c, P[k].a), v))); }
    else base = extra[vi - NV];
    float hgt = (vi % 2) ? 1.3f : 2.8f; v3 o = add(base, V(0, hgt, 0));
    // inside something? probe
    // inside something (a solid block over a floor that is paintable underneath)? most level rays then hit backs
    int bb = 0, pr = 0; for (int k = 0; k < 32; k++) { double z = rnd() * 0.5 - 0.25, a = 6.2831853 * k / 32; double s = sqrt(1 - z * z); v3 d = V(s * cos(a), z, s * sin(a)); float th; int h = trace(o, d, 60.0f, &th); if (h >= 0) { pr++; if (dot(T[h].n, d) > 0) bb++; } }
    // a rider can't be where a block's top is just above the floor (the floor runs on under the block)
    float tu; int hu = trace(add(base, V(0, 0.1f, 0)), V(0, 1, 0), 2.5f, &tu); int inBlock = hu >= 0 && dot(T[hu].n, V(0, 1, 0)) > 0;
    if (bb >= 12 || inBlock) { skipped++; continue; }
    kept++;
    for (int k = 0; k < NR; k++) {
      double z = rnd() * 1.7 - 0.85, a = rnd() * 6.2831853; double s = sqrt(1 - z * z); v3 d = V(s * cos(a), z, s * sin(a)); float th; int h = trace(o, d, 150.0f, &th); rays++;
      if (h < 0) { if (d.y < -0.15f) { voidDown++; if (vo) fprintf(vo, "%.2f %.2f %.2f %.3f %.3f %.3f\n", o.x, o.y, o.z, d.x, d.y, d.z); } continue; }
      if (th < 1.5f) continue;
      if (dot(T[h].n, d) > 0) { back++; hits[h]++; if (lastvp[h] != vi) { lastvp[h] = vi; hitvp[h]++; } if (th < mind[h]) { mind[h] = th; seenFrom[h] = o; } } else front++;
    }
  }
  if (vo) fclose(vo);
  printf("map %d: tris %d, viewpoints kept %ld (skipped %ld inside), rays %ld, front %ld, BACK %ld (%.4f%%), void-down %ld\n", mi, NT, kept, skipped, rays, front, back, 100.0 * back / (front + back + 1), voidDown);
  // per-triangle list for clustering (written out)
  sprintf(fn, "%s/%d.back", argv[1], mi); f = fopen(fn, "w");
  for (int i = 0; i < NT; i++) if (hits[i]) { v3 c = mul(add(T[i].a, add(T[i].b, T[i].c)), 1.0f / 3); fprintf(f, "%d %s %d %d %d %.2f %.2f %.2f %.2f %.2f %.2f %.2f %.2f %.2f %.2f\n", i, T[i].slot < ns ? slots[T[i].slot] : "?", T[i].kind, hits[i], hitvp[i], c.x, c.y, c.z, T[i].n.x, T[i].n.y, T[i].n.z, mind[i], seenFrom[i].x, seenFrom[i].y, seenFrom[i].z); }
  fclose(f);
  return 0;
}
