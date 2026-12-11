// Decksplash Revived - Photon "Protocol 1.6" reader/writer for the player-hosted server.
// The server only understands what it needs (op parameters, property keys, a few well-known values) and passes
// everything else through byte for byte (Raw), so game data with Unity types (Vector3, PhotonPlayer, ...) is
// forwarded exactly as the sender wrote it. Pure .NET 3.5, no Unity.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DeckSplashRevival.Net
{
    /// <summary>One complete typed value (type code included), kept as the sender's bytes.</summary>
    public sealed class Raw
    {
        public readonly byte[] Bytes;
        public Raw(byte[] b) { Bytes = b; }
        public override bool Equals(object o)
        {
            Raw r = o as Raw;
            if (r == null || r.Bytes.Length != Bytes.Length) return false;
            for (int i = 0; i < Bytes.Length; i++) if (Bytes[i] != r.Bytes[i]) return false;
            return true;
        }
        public override int GetHashCode()
        {
            int h = 17;
            for (int i = 0; i < Bytes.Length; i++) h = h * 31 + Bytes[i];
            return h;
        }
        public override string ToString() { return "Raw(" + (Bytes.Length > 0 ? ((char)Bytes[0]).ToString() : "") + "," + Bytes.Length + ")"; }
    }

    /// <summary>A Photon hashtable: keys decoded (plus their original bytes), values usually Raw.</summary>
    public sealed class PHash
    {
        public sealed class Entry { public object Key; public byte[] KeyRaw; public object Value; }
        readonly Dictionary<object, Entry> _map = new Dictionary<object, Entry>();
        readonly List<Entry> _order = new List<Entry>();

        public int Count { get { return _order.Count; } }
        public IEnumerable<Entry> Entries { get { return _order; } }

        public void Set(object key, object value, byte[] keyRaw = null)
        {
            Entry e;
            if (_map.TryGetValue(key, out e)) { e.Value = value; if (keyRaw != null) e.KeyRaw = keyRaw; return; }
            e = new Entry { Key = key, KeyRaw = keyRaw, Value = value };
            _map[key] = e;
            _order.Add(e);
        }

        public bool Remove(object key)
        {
            Entry e;
            if (!_map.TryGetValue(key, out e)) return false;
            _map.Remove(key);
            _order.Remove(e);
            return true;
        }

        public bool Contains(object key) { return _map.ContainsKey(key); }

        public object Get(object key)
        {
            Entry e;
            return _map.TryGetValue(key, out e) ? e.Value : null;
        }

        /// <summary>The value decoded to a plain .NET value (Raw values are decoded on the fly).</summary>
        public object GetDecoded(object key)
        {
            object v = Get(key);
            Raw r = v as Raw;
            return r != null ? P16.Decode(r) : v;
        }

        public PHash Clone()
        {
            PHash h = new PHash();
            foreach (Entry e in _order) h.Set(e.Key, e.Value, e.KeyRaw);
            return h;
        }
    }

    public static class P16
    {
        // ---------------- reading ----------------
        public sealed class Reader
        {
            readonly byte[] _b;
            int _p;
            public Reader(byte[] b, int offset) { _b = b; _p = offset; }
            public int Position { get { return _p; } }
            public bool AtEnd { get { return _p >= _b.Length; } }

            void Need(int n) { if (_p + n > _b.Length) throw new EndOfStreamException("message too short"); }
            public byte Byte() { Need(1); return _b[_p++]; }
            public short Short() { Need(2); short v = (short)((_b[_p] << 8) | _b[_p + 1]); _p += 2; return v; }
            public int Int() { Need(4); int v = (_b[_p] << 24) | (_b[_p + 1] << 16) | (_b[_p + 2] << 8) | _b[_p + 3]; _p += 4; return v; }
            public long Long() { long hi = (uint)Int(), lo = (uint)Int(); return (hi << 32) | lo; }
            public float Float()
            {
                Need(4);
                byte[] t = { _b[_p + 3], _b[_p + 2], _b[_p + 1], _b[_p] };
                _p += 4;
                if (!BitConverter.IsLittleEndian) Array.Reverse(t);
                return BitConverter.ToSingle(t, 0);
            }
            public double Double()
            {
                Need(8);
                byte[] t = new byte[8];
                for (int i = 0; i < 8; i++) t[i] = _b[_p + 7 - i];
                _p += 8;
                if (!BitConverter.IsLittleEndian) Array.Reverse(t);
                return BitConverter.ToDouble(t, 0);
            }
            public string String()
            {
                int n = (ushort)Short();
                Need(n);
                string s = n == 0 ? "" : Encoding.UTF8.GetString(_b, _p, n);
                _p += n;
                return s;
            }
            public byte[] Bytes(int n) { Need(n); byte[] r = new byte[n]; Buffer.BlockCopy(_b, _p, r, 0, n); _p += n; return r; }
            public void Skip(int n) { Need(n); _p += n; }

            /// <summary>Skips the value of the given type (the type code has already been read).</summary>
            public void SkipValue(byte t)
            {
                switch (t)
                {
                    case 0: case 42: return;
                    case (byte)'b': case (byte)'o': Skip(1); return;
                    case (byte)'k': Skip(2); return;
                    case (byte)'i': case (byte)'f': Skip(4); return;
                    case (byte)'l': case (byte)'d': Skip(8); return;
                    case (byte)'s': Skip((ushort)Short()); return;
                    case (byte)'x': { int n = Int(); Skip(n); return; }
                    case (byte)'n': { int n = Int(); Skip(4 * n); return; }
                    case (byte)'a': { int n = (ushort)Short(); for (int i = 0; i < n; i++) Skip((ushort)Short()); return; }
                    case (byte)'z': { int n = (ushort)Short(); for (int i = 0; i < n; i++) SkipTyped(); return; }
                    case (byte)'h': { int n = (ushort)Short(); for (int i = 0; i < n; i++) { SkipTyped(); SkipTyped(); } return; }
                    case (byte)'c': { Byte(); int n = (ushort)Short(); Skip(n); return; }
                    case (byte)'D':
                        {
                            byte kt = Byte(), vt = Byte();
                            int n = (ushort)Short();
                            for (int i = 0; i < n; i++)
                            {
                                if (kt == 0 || kt == 42) SkipTyped(); else SkipValue(kt);
                                if (vt == 0 || vt == 42) SkipTyped(); else SkipValue(vt);
                            }
                            return;
                        }
                    case (byte)'y': SkipArrayBody(); return;
                    case (byte)'e': Byte(); SkipParams(); return;
                    case (byte)'q': Byte(); SkipParams(); return;
                    case (byte)'p': Byte(); Short(); SkipTyped(); SkipParams(); return;
                    default: throw new InvalidDataException("unknown Photon type " + t);
                }
            }

            void SkipArrayBody()
            {
                int n = (ushort)Short();
                byte et = Byte();
                switch (et)
                {
                    case (byte)'y': for (int i = 0; i < n; i++) SkipArrayBody(); return;
                    case (byte)'x': for (int i = 0; i < n; i++) { int len = Int(); Skip(len); } return;
                    case (byte)'c': Byte(); for (int i = 0; i < n; i++) Skip((ushort)Short()); return;
                    case (byte)'D':
                        {
                            byte kt = Byte(), vt = Byte();
                            for (int i = 0; i < n; i++)
                            {
                                int c = (ushort)Short();
                                for (int j = 0; j < c; j++)
                                {
                                    if (kt == 0) SkipTyped(); else SkipValue(kt);
                                    if (vt == 0) SkipTyped(); else SkipValue(vt);
                                }
                            }
                            return;
                        }
                    default: for (int i = 0; i < n; i++) SkipValue(et); return;
                }
            }

            public void SkipTyped() { SkipValue(Byte()); }
            void SkipParams() { int n = (ushort)Short(); for (int i = 0; i < n; i++) { Byte(); SkipTyped(); } }

            /// <summary>Reads one typed value. Simple values are decoded; hashtables become PHash (values Raw); anything
            /// else (object arrays, typed arrays, dictionaries, custom types) stays Raw.</summary>
            public object Typed()
            {
                int start = _p;
                byte t = Byte();
                switch (t)
                {
                    case 0: case 42: return null;
                    case (byte)'b': return Byte();
                    case (byte)'o': return Byte() != 0;
                    case (byte)'k': return Short();
                    case (byte)'i': return Int();
                    case (byte)'l': return Long();
                    case (byte)'f': return Float();
                    case (byte)'d': return Double();
                    case (byte)'s': return String();
                    case (byte)'x': return Bytes(Int());
                    case (byte)'n': { int n = Int(); int[] a = new int[n]; for (int i = 0; i < n; i++) a[i] = Int(); return a; }
                    case (byte)'a': { int n = (ushort)Short(); string[] a = new string[n]; for (int i = 0; i < n; i++) a[i] = String(); return a; }
                    case (byte)'h':
                        {
                            int n = (ushort)Short();
                            PHash h = new PHash();
                            for (int i = 0; i < n; i++)
                            {
                                int ks = _p;
                                object key = Typed();
                                byte[] keyRaw = Slice(ks, _p);
                                if (key == null || key is PHash) key = new Raw(keyRaw);
                                int vs = _p;
                                SkipTyped();
                                h.Set(key, new Raw(Slice(vs, _p)), keyRaw);
                            }
                            return h;
                        }
                    case (byte)'y':
                        {
                            // typed arrays of simple values (the client sends int[] this way) are decoded; the rest stays Raw
                            int save = _p;
                            int n = (ushort)Short();
                            byte et = Byte();
                            switch (et)
                            {
                                case (byte)'i': { int[] a = new int[n]; for (int i = 0; i < n; i++) a[i] = Int(); return a; }
                                case (byte)'o': { bool[] a = new bool[n]; for (int i = 0; i < n; i++) a[i] = Byte() != 0; return a; }
                                case (byte)'s': { string[] a = new string[n]; for (int i = 0; i < n; i++) a[i] = String(); return a; }
                            }
                            _p = save;
                            SkipValue(t);
                            return new Raw(Slice(start, _p));
                        }
                    default:
                        SkipValue(t);
                        return new Raw(Slice(start, _p));
                }
            }

            byte[] Slice(int from, int to) { byte[] r = new byte[to - from]; Buffer.BlockCopy(_b, from, r, 0, r.Length); return r; }

            public Dictionary<byte, object> Params()
            {
                int n = (ushort)Short();
                Dictionary<byte, object> d = new Dictionary<byte, object>(n);
                for (int i = 0; i < n; i++) { byte k = Byte(); d[k] = Typed(); }
                return d;
            }
        }

        /// <summary>Fully decodes a Raw value of a simple type; returns the Raw itself for anything complex.</summary>
        public static object Decode(Raw r)
        {
            if (r == null || r.Bytes.Length == 0) return null;
            try { return new Reader(r.Bytes, 0).Typed(); }
            catch { return r; }
        }

        // ---------------- writing ----------------
        public sealed class Writer
        {
            readonly MemoryStream _m = new MemoryStream(256);
            public void Byte(byte v) { _m.WriteByte(v); }
            public void Short(short v) { _m.WriteByte((byte)(v >> 8)); _m.WriteByte((byte)v); }
            public void Int(int v) { _m.WriteByte((byte)(v >> 24)); _m.WriteByte((byte)(v >> 16)); _m.WriteByte((byte)(v >> 8)); _m.WriteByte((byte)v); }
            public void Long(long v) { Int((int)(v >> 32)); Int((int)v); }
            public void Bytes(byte[] b) { _m.Write(b, 0, b.Length); }
            public void Str(string s)
            {
                byte[] b = Encoding.UTF8.GetBytes(s ?? "");
                if (b.Length > short.MaxValue) throw new ArgumentException("string too long");
                Short((short)b.Length);
                Bytes(b);
            }
            public byte[] ToArray() { return _m.ToArray(); }
            public int Length { get { return (int)_m.Length; } }

            public void Typed(object v)
            {
                if (v == null) { Byte(42); return; }
                Raw raw = v as Raw;
                if (raw != null) { Bytes(raw.Bytes); return; }
                if (v is byte) { Byte((byte)'b'); Byte((byte)v); return; }
                if (v is bool) { Byte((byte)'o'); Byte((bool)v ? (byte)1 : (byte)0); return; }
                if (v is short) { Byte((byte)'k'); Short((short)v); return; }
                if (v is int) { Byte((byte)'i'); Int((int)v); return; }
                if (v is long) { Byte((byte)'l'); Long((long)v); return; }
                if (v is float)
                {
                    Byte((byte)'f');
                    byte[] t = BitConverter.GetBytes((float)v);
                    if (BitConverter.IsLittleEndian) Array.Reverse(t);
                    Bytes(t);
                    return;
                }
                if (v is double)
                {
                    Byte((byte)'d');
                    byte[] t = BitConverter.GetBytes((double)v);
                    if (BitConverter.IsLittleEndian) Array.Reverse(t);
                    Bytes(t);
                    return;
                }
                string s = v as string;
                if (s != null) { Byte((byte)'s'); Str(s); return; }
                byte[] ba = v as byte[];
                if (ba != null) { Byte((byte)'x'); Int(ba.Length); Bytes(ba); return; }
                int[] ia = v as int[];
                if (ia != null) { Byte((byte)'n'); Int(ia.Length); foreach (int x in ia) Int(x); return; }
                string[] sa = v as string[];
                if (sa != null) { Byte((byte)'a'); Short((short)sa.Length); foreach (string x in sa) Str(x); return; }
                bool[] boa = v as bool[];
                if (boa != null) { Byte((byte)'y'); Short((short)boa.Length); Byte((byte)'o'); foreach (bool x in boa) Byte(x ? (byte)1 : (byte)0); return; }
                object[] oa = v as object[];
                if (oa != null) { Byte((byte)'z'); Short((short)oa.Length); foreach (object x in oa) Typed(x); return; }
                PHash h = v as PHash;
                if (h != null)
                {
                    Byte((byte)'h');
                    Short((short)h.Count);
                    foreach (PHash.Entry e in h.Entries)
                    {
                        if (e.KeyRaw != null) Bytes(e.KeyRaw); else Typed(e.Key);
                        Typed(e.Value);
                    }
                    return;
                }
                throw new ArgumentException("can't write " + v.GetType().Name);
            }

            public void Params(Dictionary<byte, object> p)
            {
                if (p == null) { Short(0); return; }
                Short((short)p.Count);
                foreach (KeyValuePair<byte, object> kv in p) { Byte(kv.Key); Typed(kv.Value); }
            }
        }

        /// <summary>Byte-exact encoding of any value (used to compare values the way the server stores them).</summary>
        public static byte[] Encode(object v)
        {
            Writer w = new Writer();
            w.Typed(v);
            return w.ToArray();
        }

        public static bool SameValue(object a, object b)
        {
            byte[] x = Encode(a), y = Encode(b);
            if (x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
            return true;
        }
    }
}
