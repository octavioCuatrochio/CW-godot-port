// Golden-vector generator for MatchServerRs (PLAN.md Phase 1, "Done when": bit-exact maths).
// Runs the port's real Vectors.cs / Mathf.cs and the .NET runtime; writes fixtures the Rust tests compare against.
//   dotnet run -c Release -- <outdir> [records=1000000]
// Files: inputs.bin (records x 12 f32), <case>.hash (u64 FNV-1a per block of 1000 records), unity_random.bin,
//        system_random.bin, format_f32.txt, format_f64.txt, sort.txt
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CW.Port;
using SysRandom = System.Random;

static class Gen
{
    const int Block = 1000;
    const int Cols = 12;
    static Vector3 V3(float[] r, int o) => new Vector3(r[o], r[o + 1], r[o + 2]);
    static void P(List<float> o, Vector3 v) { o.Add(v.x); o.Add(v.y); o.Add(v.z); }
    static void P(List<float> o, Quaternion q) { o.Add(q.x); o.Add(q.y); o.Add(q.z); o.Add(q.w); }
    static Quaternion Q(float[] r, int o, long i) { var q = new Quaternion(r[o], r[o + 1], r[o + 2], r[o + 3]); return (i % 2 == 0) ? Quaternion.Normalize(q) : q; }

    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : "out";
        int n = args.Length > 1 ? int.Parse(args[1]) : 1000000;
        Directory.CreateDirectory(dir);
        var rng = new SysRandom(20260101);
        var inputs = new float[n][];
        for (int i = 0; i < n; i++)
        {
            var r = new float[Cols];
            float scale = (i % 4) switch { 0 => 10f, 1 => 1f, 2 => 100f, _ => 1000f };
            for (int c = 0; c < Cols; c++)
            {
                double u = rng.NextDouble() * 2 - 1;
                r[c] = (float)(u * scale);
                if (rng.Next(50) == 0) r[c] = new float[] { 0f, 1f, -1f, 0.5f, 90f, 180f, 360f }[rng.Next(7)];
            }
            // r[6] and r[11] are t-like weights: mix of [0,1] and wider
            if (i % 3 != 0) r[6] = (float)rng.NextDouble();
            inputs[i] = r;
        }
        using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "inputs.bin"))))
        {
            bw.Write(n);
            foreach (var r in inputs) foreach (var f in r) bw.Write(f);
        }
        var cases = new SortedDictionary<string, Func<float[], long, float[]>>();
        void C(string name, Func<float[], long, List<float>, bool> f) =>
            cases[name] = (r, i) => { var o = new List<float>(); f(r, i, o); return o.ToArray(); };

        // ---- Vector3
        C("v3_lerp", (r, i, o) => { P(o, Vector3.Lerp(V3(r, 0), V3(r, 3), r[6])); return true; });
        C("v3_cross", (r, i, o) => { P(o, Vector3.Cross(V3(r, 0), V3(r, 3))); return true; });
        C("v3_dot", (r, i, o) => { o.Add(Vector3.Dot(V3(r, 0), V3(r, 3))); return true; });
        C("v3_normalized", (r, i, o) => { var a = V3(r, 0); P(o, a.normalized); o.Add(a.magnitude); o.Add(a.sqrMagnitude); return true; });
        C("v3_slerp", (r, i, o) => { P(o, Vector3.Slerp(V3(r, 0), V3(r, 3), r[6])); return true; });
        C("v3_reflect", (r, i, o) => { var nrm = V3(r, 3); if (i % 2 == 0) nrm = nrm.normalized; P(o, Vector3.Reflect(V3(r, 0), nrm)); return true; });
        C("v3_project", (r, i, o) => { var a = V3(r, 0); var b = V3(r, 3); P(o, Vector3.Project(a, b)); P(o, Vector3.ProjectOnPlane(a, b)); P(o, Vector3.Exclude(a, b)); return true; });
        C("v3_angle_dist", (r, i, o) => { var a = V3(r, 0); var b = V3(r, 3); o.Add(Vector3.Angle(a, b)); o.Add(Vector3.Distance(a, b)); return true; });
        C("v3_movetowards", (r, i, o) => { P(o, Vector3.MoveTowards(V3(r, 0), V3(r, 3), r[6] * 50f)); return true; });
        C("v3_clampmag", (r, i, o) => { P(o, Vector3.ClampMagnitude(V3(r, 0), Mathf.Abs(r[8]))); return true; });
        C("v3_smoothdamp", (r, i, o) => { var vel = V3(r, 6); var res = Vector3.SmoothDamp(V3(r, 0), V3(r, 3), ref vel, Mathf.Abs(r[9]) * 0.01f, Mathf.Abs(r[10]), 0.05f); P(o, res); P(o, vel); return true; });
        C("v3_rotatetowards", (r, i, o) => { P(o, Vector3.RotateTowards(V3(r, 0), V3(r, 3), r[6], Mathf.Abs(r[8]))); return true; });
        C("v3_minmaxscale", (r, i, o) => { var a = V3(r, 0); var b = V3(r, 3); P(o, Vector3.Min(a, b)); P(o, Vector3.Max(a, b)); P(o, Vector3.Scale(a, b)); return true; });
        C("v3_ops", (r, i, o) => { var a = V3(r, 0); var b = V3(r, 3); P(o, a + b); P(o, a - b); P(o, -a); P(o, a * r[6]); P(o, r[6] * a); P(o, a / (r[8] == 0 ? 1f : r[8])); return true; });
        // ---- Vector2 / Vector4
        C("v2_misc", (r, i, o) => { var a = new Vector2(r[0], r[1]); var b = new Vector2(r[3], r[4]); var l = Vector2.Lerp(a, b, r[6]); o.Add(l.x); o.Add(l.y); o.Add(a.magnitude); var nn = a.normalized; o.Add(nn.x); o.Add(nn.y); o.Add(Vector2.Distance(a, b)); o.Add(Vector2.Dot(a, b)); var cm = Vector2.ClampMagnitude(a, Mathf.Abs(r[8])); o.Add(cm.x); o.Add(cm.y); return true; });
        C("v4_misc", (r, i, o) => { var a = new Vector4(r[0], r[1], r[2], r[3]); var b = new Vector4(r[4], r[5], r[7], r[8]); var l = Vector4.Lerp(a, b, r[6]); o.Add(l.x); o.Add(l.y); o.Add(l.z); o.Add(l.w); o.Add(a.magnitude); var nn = a.normalized; o.Add(nn.x); o.Add(nn.y); o.Add(nn.z); o.Add(nn.w); o.Add(Vector4.Dot(a, b)); return true; });
        // ---- Quaternion
        C("q_euler", (r, i, o) => { var q = Quaternion.Euler(r[0] * 30f, r[1] * 30f, r[2] * 30f); P(o, q); P(o, q.eulerAngles); return true; });
        C("q_euler_angles_any", (r, i, o) => { P(o, Q(r, 0, i).eulerAngles); return true; });
        C("q_mul", (r, i, o) => { P(o, Q(r, 0, i) * Q(r, 4, i + 1)); return true; });
        C("q_mulv", (r, i, o) => { P(o, Q(r, 0, i) * V3(r, 4)); return true; });
        C("q_slerp_lerp", (r, i, o) => { var a = Q(r, 0, i); var b = Q(r, 4, i / 2); P(o, Quaternion.Slerp(a, b, r[6])); P(o, Quaternion.Lerp(a, b, r[6])); P(o, Quaternion.SlerpUnclamped(a, b, r[8])); P(o, Quaternion.LerpUnclamped(a, b, r[8])); return true; });
        C("q_look_fromto", (r, i, o) => { var a = V3(r, 0); var b = V3(r, 3); P(o, Quaternion.LookRotation(a)); P(o, Quaternion.LookRotation(a, b)); P(o, Quaternion.FromToRotation(a, b)); return true; });
        C("q_angleaxis", (r, i, o) => { P(o, Quaternion.AngleAxis(r[8] * 0.5f, V3(r, 0))); return true; });
        C("q_angle_inv_norm", (r, i, o) => { var a = Q(r, 0, i); var b = Q(r, 4, i / 2); o.Add(Quaternion.Angle(a, b)); P(o, Quaternion.Inverse(a)); P(o, Quaternion.Normalize(a)); P(o, Quaternion.RotateTowards(a, b, Mathf.Abs(r[8]))); return true; });
        C("q_toangleaxis", (r, i, o) => { Q(r, 0, i).ToAngleAxis(out float ang, out Vector3 ax); o.Add(ang); P(o, ax); return true; });
        // ---- Mathf
        C("mathf_trig", (r, i, o) => { float x = r[0] * 0.1f; o.Add(Mathf.Sin(x)); o.Add(Mathf.Cos(x)); o.Add(Mathf.Tan(x)); o.Add(Mathf.Atan(x)); o.Add(Mathf.Atan2(r[1], r[2])); float u = Mathf.Clamp(r[3] * 0.001f, -1f, 1f); o.Add(Mathf.Asin(u)); o.Add(Mathf.Acos(u)); return true; });
        C("mathf_pow_exp_log", (r, i, o) => { o.Add(Mathf.Pow(Mathf.Abs(r[0]), r[1] * 0.1f)); o.Add(Mathf.Exp(r[2] * 0.05f)); o.Add(Mathf.Log(Mathf.Abs(r[3]) + 1e-3f)); o.Add(Mathf.Log10(Mathf.Abs(r[4]) + 1e-3f)); o.Add(Mathf.Log(Mathf.Abs(r[5]) + 1e-3f, Mathf.Abs(r[6]) + 1.5f)); o.Add(Mathf.Sqrt(Mathf.Abs(r[7]))); return true; });
        C("mathf_round", (r, i, o) => { float x = r[0]; o.Add(Mathf.Round(x)); o.Add(Mathf.Floor(x)); o.Add(Mathf.Ceil(x)); o.Add(Mathf.RoundToInt(x)); o.Add(Mathf.FloorToInt(x)); o.Add(Mathf.CeilToInt(x)); o.Add(Mathf.Sign(x)); float h = (float)Math.Floor(x) + 0.5f; o.Add(Mathf.Round(h)); o.Add(Mathf.RoundToInt(h)); return true; });
        C("mathf_lerp", (r, i, o) => { o.Add(Mathf.Lerp(r[0], r[1], r[6])); o.Add(Mathf.LerpUnclamped(r[0], r[1], r[8])); o.Add(Mathf.LerpAngle(r[0], r[1], r[6])); o.Add(Mathf.InverseLerp(r[0], r[1], r[2])); o.Add(Mathf.MoveTowards(r[0], r[1], Mathf.Abs(r[3]))); o.Add(Mathf.MoveTowardsAngle(r[0], r[1], Mathf.Abs(r[3]))); o.Add(Mathf.SmoothStep(r[0], r[1], r[6])); return true; });
        C("mathf_angles", (r, i, o) => { o.Add(Mathf.Repeat(r[0], Mathf.Abs(r[1]) + 0.5f)); o.Add(Mathf.PingPong(r[0], Mathf.Abs(r[1]) + 0.5f)); o.Add(Mathf.DeltaAngle(r[0], r[1])); o.Add(Mathf.Gamma(r[2], Mathf.Abs(r[3]) + 1f, 2.2f)); o.Add(Mathf.LinearToGammaSpace(Mathf.Abs(r[6]))); o.Add(Mathf.GammaToLinearSpace(Mathf.Abs(r[6]))); o.Add(Mathf.Approximately(r[0], r[0] * 1.0000001f) ? 1f : 0f); return true; });
        C("mathf_smoothdamp", (r, i, o) => { float vel = r[4]; float res = Mathf.SmoothDamp(r[0], r[1], ref vel, Mathf.Abs(r[2]) * 0.01f, Mathf.Abs(r[3]), 0.05f); o.Add(res); o.Add(vel); float vel2 = r[5]; o.Add(Mathf.SmoothDampAngle(r[0], r[1], ref vel2, Mathf.Abs(r[2]) * 0.01f, Mathf.Abs(r[3]), 0.05f)); o.Add(vel2); return true; });
        C("mathf_clamp_minmax", (r, i, o) => { float lo = Mathf.Min(r[1], r[2]), hi = Mathf.Max(r[1], r[2]); o.Add(Mathf.Clamp(r[0], lo, hi)); o.Add(Mathf.Clamp01(r[0])); o.Add(Mathf.Min(r[0], r[1])); o.Add(Mathf.Max(r[0], r[1])); int a = (int)r[3], b = (int)r[4]; o.Add(Mathf.Clamp(a, Mathf.Min(a, b), Mathf.Max(a, b))); o.Add(Mathf.NextPowerOfTwo(Math.Abs((int)r[5]) + 1)); o.Add(Mathf.ClosestPowerOfTwo(Math.Abs((int)r[5]) + 1)); return true; });

        foreach (var (name, f) in cases)
        {
            int blocks = (n + Block - 1) / Block;
            using var bw = new BinaryWriter(File.Create(Path.Combine(dir, name + ".hash")));
            bw.Write(n); bw.Write(blocks);
            for (int b = 0; b < blocks; b++)
            {
                ulong h = 14695981039346656037UL;
                for (int i = b * Block; i < Math.Min(n, (b + 1) * Block); i++)
                {
                    foreach (float v in f(inputs[i], i)) { uint bits = BitConverter.SingleToUInt32Bits(v); for (int k = 0; k < 4; k++) { h ^= (byte)(bits >> (8 * k)); h *= 1099511628211UL; } }
                }
                bw.Write(h);
            }
        }
        Console.WriteLine($"{cases.Count} cases, {n} records");

        // ---- float -> int conversions (.NET 10 saturating semantics, NaN -> 0)
        {
            var vals = new float[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 3e9f, -3e9f, 2147483520f, 2147483648f, -2147483648f, -2147483904f, 1e20f, -1e20f, 0.5f, 1.5f, 2.5f, -0.5f, -1.5f, -2.5f, 0.49999997f, 255.5f, 65535.5f, -0.0f, 4294967296f, 1e10f };
            using var sw = new StreamWriter(Path.Combine(dir, "saturate.txt"));
            foreach (var v in vals)
                sw.WriteLine(BitConverter.SingleToUInt32Bits(v).ToString("x8") + " " + (int)v + " " + (uint)v + " " + (long)v + " " + (byte)(int)v + " " + Mathf.RoundToInt(v) + " " + Mathf.FloorToInt(v) + " " + Mathf.CeilToInt(v) + " " + (int)(double)v);
        }
        // ---- Unity Random (port's xorshift128): seeds -> 60 draws
        using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "unity_random.bin"))))
        {
            var seeds = new[] { 0, 1, 42, -7, 123456789, int.MaxValue, int.MinValue, 20260101 };
            bw.Write(seeds.Length);
            foreach (int s in seeds)
            {
                bw.Write(s);
                CW.Port.Random.InitState(s);
                for (int k = 0; k < 20; k++) bw.Write(CW.Port.Random.value);
                for (int k = 0; k < 10; k++) bw.Write(CW.Port.Random.Range(-3.5f, 7.25f));
                for (int k = 0; k < 10; k++) bw.Write(CW.Port.Random.Range(-5, 100));
                for (int k = 0; k < 5; k++) bw.Write(CW.Port.Random.Range(10, -10));
                for (int k = 0; k < 5; k++) { var v = CW.Port.Random.insideUnitSphere; bw.Write(v.x); bw.Write(v.y); bw.Write(v.z); }
                for (int k = 0; k < 5; k++) { var v = CW.Port.Random.insideUnitCircle; bw.Write(v.x); bw.Write(v.y); }
                for (int k = 0; k < 3; k++) { var q = CW.Port.Random.rotation; bw.Write(q.x); bw.Write(q.y); bw.Write(q.z); bw.Write(q.w); }
            }
        }
        // ---- System.Random(seed)
        using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "system_random.bin"))))
        {
            var seeds = new[] { 0, 1, 42, -1, -7, 12345, 987654321, int.MaxValue, int.MinValue, 20260101 };
            bw.Write(seeds.Length);
            foreach (int s in seeds)
            {
                bw.Write(s);
                var rr = new SysRandom(s);
                for (int k = 0; k < 20; k++) bw.Write(rr.Next());
                for (int k = 0; k < 20; k++) bw.Write(rr.Next(100));
                for (int k = 0; k < 20; k++) bw.Write(rr.Next(-50, 1234));
                for (int k = 0; k < 10; k++) bw.Write(rr.Next(int.MinValue, int.MaxValue));   // large range path
                for (int k = 0; k < 20; k++) bw.Write(rr.NextDouble());
                for (int k = 0; k < 20; k++) bw.Write(rr.NextSingle());
                var buf = new byte[16]; rr.NextBytes(buf); bw.Write(buf);
            }
        }
        // ---- number formatting
        {
            var rf = new SysRandom(7);
            using var f32 = new StreamWriter(Path.Combine(dir, "format_f32.txt"));
            using var f64 = new StreamWriter(Path.Combine(dir, "format_f64.txt"));
            var spec32 = new float[] { 0f, -0f, 1f, -1f, 0.1f, 0.5f, 100f, 1e7f, 1e8f, 1e9f, 1e10f, 123456789f, 16777216f, 0.0001f, 0.00001f, 1e-5f, 1.5e-7f, float.MaxValue, float.MinValue, float.Epsilon, float.NaN, float.PositiveInfinity, float.NegativeInfinity, 3.14159274f, 0.3f, 1234.5678f, 99999.99f, 1e15f, 1e-3f };
            for (int i = 0; i < 300000; i++)
            {
                float v;
                if (i < spec32.Length) v = spec32[i];
                else if (i % 3 == 0) v = BitConverter.UInt32BitsToSingle((uint)rf.NextInt64(0, 1L << 32));
                else if (i % 3 == 1) v = (float)((rf.NextDouble() - 0.5) * Math.Pow(10, rf.Next(-8, 12)));
                else v = rf.Next(-100000, 100000) / (float)(1 << rf.Next(0, 10));
                f32.WriteLine(BitConverter.SingleToUInt32Bits(v).ToString("x8") + " " + v.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            var spec64 = new double[] { 0.0, -0.0, 1.0, 0.1, 1e14, 1e15, 1e16, 123456789012345678.0, 0.0001, 0.00001, double.MaxValue, double.Epsilon, double.NaN, double.PositiveInfinity, 1234567.891, 0.3, 1e-7 };
            for (int i = 0; i < 300000; i++)
            {
                double v;
                if (i < spec64.Length) v = spec64[i];
                else if (i % 3 == 0) v = BitConverter.UInt64BitsToDouble((ulong)rf.NextInt64());
                else if (i % 3 == 1) v = (rf.NextDouble() - 0.5) * Math.Pow(10, rf.Next(-10, 20));
                else v = rf.Next(-1000000, 1000000) / (double)(1 << rf.Next(0, 20));
                f64.WriteLine(BitConverter.DoubleToUInt64Bits(v).ToString("x16") + " " + v.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        // ---- Array.Sort (introsort) with ties: "len k0 k1 ... -> perm"
        {
            var rs = new SysRandom(99);
            using var sw = new StreamWriter(Path.Combine(dir, "sort.txt"));
            for (int t = 0; t < 3000; t++)
            {
                int len = t < 40 ? t : rs.Next(0, t % 7 == 0 ? 600 : 80);
                int range = new[] { 2, 3, 5, 10, 1000000 }[rs.Next(5)];
                var keys = new int[len]; for (int k = 0; k < len; k++) keys[k] = rs.Next(range);
                var idx = new int[len]; for (int k = 0; k < len; k++) idx[k] = k;
                if (t % 2 == 0) Array.Sort(idx, (a, b) => keys[a].CompareTo(keys[b]));
                else { var l = new List<int>(idx); l.Sort((a, b) => keys[a].CompareTo(keys[b])); idx = l.ToArray(); }
                sw.WriteLine(len + " " + string.Join(",", keys) + " " + string.Join(",", idx));
            }
        }
    }
}
