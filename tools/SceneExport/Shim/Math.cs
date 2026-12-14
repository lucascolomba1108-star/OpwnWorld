// Minimal stand-in for the UnityEngine math types, written from the public API documentation.
// Only used by tools/SceneExport to run the game's procedural builders outside the editor.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = 3.14159274f;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;
        public const float Infinity = float.PositiveInfinity;
        public const float NegativeInfinity = float.NegativeInfinity;
        public static readonly float Epsilon = float.Epsilon;

        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Asin(float f) => (float)Math.Asin(f);
        public static float Acos(float f) => (float)Math.Acos(f);
        public static float Atan(float f) => (float)Math.Atan(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int v) => Math.Abs(v);
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Min(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i]; return m; }
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Min(params int[] v) { int m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i]; return m; }
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Max(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i]; return m; }
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Max(params int[] v) { int m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i]; return m; }
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Exp(float p) => (float)Math.Exp(p);
        public static float Log(float f) => (float)Math.Log(f);
        public static float Log(float f, float b) => (float)Math.Log(f, b);
        public static float Log10(float f) => (float)Math.Log10(f);
        public static float Ceil(float f) => (float)Math.Ceiling(f);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float LerpAngle(float a, float b, float t)
        {
            float d = Repeat(b - a, 360f);
            if (d > 180f) d -= 360f;
            return a + d * Clamp01(t);
        }
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float MoveTowards(float current, float target, float maxDelta)
            => Abs(target - current) <= maxDelta ? target : current + Sign(target - current) * maxDelta;
        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float d = DeltaAngle(current, target);
            if (-maxDelta < d && d < maxDelta) return target;
            return MoveTowards(current, current + d, maxDelta);
        }
        public static float SmoothStep(float from, float to, float t)
        {
            t = Clamp01(t);
            t = -2f * t * t * t + 3f * t * t;
            return to * t + from * (1f - t);
        }
        public static float SmoothDamp(float current, float target, ref float velocity, float smoothTime)
            => SmoothDamp(current, target, ref velocity, smoothTime, Infinity, Time.deltaTime);
        public static float SmoothDamp(float current, float target, ref float velocity, float smoothTime, float maxSpeed)
            => SmoothDamp(current, target, ref velocity, smoothTime, maxSpeed, Time.deltaTime);
        public static float SmoothDamp(float current, float target, ref float velocity, float smoothTime, float maxSpeed, float deltaTime)
        {
            smoothTime = Max(0.0001f, smoothTime);
            float omega = 2f / smoothTime;
            float x = omega * deltaTime;
            float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            float change = current - target;
            float originalTo = target;
            float maxChange = maxSpeed * smoothTime;
            change = Clamp(change, -maxChange, maxChange);
            target = current - change;
            float temp = (velocity + omega * change) * deltaTime;
            velocity = (velocity - omega * temp) * exp;
            float output = target + (change + temp) * exp;
            if (originalTo - current > 0f == output > originalTo)
            {
                output = originalTo;
                velocity = (output - originalTo) / deltaTime;
            }
            return output;
        }
        public static float SmoothDampAngle(float current, float target, ref float velocity, float smoothTime)
        {
            target = current + DeltaAngle(current, target);
            return SmoothDamp(current, target, ref velocity, smoothTime);
        }
        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);
        public static float PingPong(float t, float length)
        {
            t = Repeat(t, length * 2f);
            return length - Abs(t - length);
        }
        public static float DeltaAngle(float current, float target)
        {
            float d = Repeat(target - current, 360f);
            if (d > 180f) d -= 360f;
            return d;
        }
        public static bool Approximately(float a, float b) => Abs(b - a) < Max(0.000001f * Max(Abs(a), Abs(b)), 1e-6f);
        public static bool IsPowerOfTwo(int v) => v > 0 && (v & (v - 1)) == 0;
        public static int NextPowerOfTwo(int v) { int p = 1; while (p < v) p <<= 1; return p; }
        public static int ClosestPowerOfTwo(int v) { int n = NextPowerOfTwo(v); int p = n >> 1; return v - p < n - v ? p : n; }
        public static float Gamma(float value, float absmax, float gamma) => Pow(Abs(value) / absmax, gamma) * absmax * Sign(value);
        public static float LinearToGammaSpace(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * Pow(v, 1f / 2.4f) - 0.055f;
        public static float GammaToLinearSpace(float v) => v <= 0.04045f ? v / 12.92f : Pow((v + 0.055f) / 1.055f, 2.4f);

        // Classic 2D gradient noise mapped to [0,1]. Not bit-identical to the engine's, only statistically similar.
        static readonly int[] Perm = BuildPerm();
        static int[] BuildPerm()
        {
            var p = new int[512];
            var src = new int[256];
            for (int i = 0; i < 256; i++) src[i] = i;
            uint s = 0x9E3779B9;
            for (int i = 255; i > 0; i--)
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                int j = (int)(s % (uint)(i + 1));
                int t = src[i]; src[i] = src[j]; src[j] = t;
            }
            for (int i = 0; i < 512; i++) p[i] = src[i & 255];
            return p;
        }
        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        static float Grad(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x + y;
                case 1: return x - y;
                case 2: return -x + y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }
        public static float PerlinNoise(float x, float y)
        {
            int xi = FloorToInt(x), yi = FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            xi &= 255; yi &= 255;
            float u = Fade(xf), v = Fade(yf);
            int aa = Perm[Perm[xi] + yi], ab = Perm[Perm[xi] + yi + 1], ba = Perm[Perm[xi + 1] + yi], bb = Perm[Perm[xi + 1] + yi + 1];
            float x1 = LerpUnclamped(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = LerpUnclamped(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return Clamp01(LerpUnclamped(x1, x2, v) * 0.5f + 0.5f);
        }
    }

    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
        public static Vector2 up => new Vector2(0, 1);
        public static Vector2 down => new Vector2(0, -1);
        public static Vector2 left => new Vector2(-1, 0);
        public static Vector2 right => new Vector2(1, 0);
        public float magnitude => Mathf.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() { this = normalized; }
        public void Set(float nx, float ny) { x = nx; y = ny; }
        public float this[int i] { get => i == 0 ? x : y; set { if (i == 0) x = value; else y = value; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
        public static Vector2 operator /(Vector2 a, Vector2 b) => new Vector2(a.x / b.x, a.y / b.y);
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public static Vector2 LerpUnclamped(Vector2 a, Vector2 b, float t) => new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        public static Vector2 Scale(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static Vector2 Min(Vector2 a, Vector2 b) => new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y));
        public static Vector2 Max(Vector2 a, Vector2 b) => new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        public static Vector2 Perpendicular(Vector2 d) => new Vector2(-d.y, d.x);
        public static float Angle(Vector2 from, Vector2 to)
        {
            float den = Mathf.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (den < 1e-15f) return 0f;
            return Mathf.Acos(Mathf.Clamp(Dot(from, to) / den, -1f, 1f)) * Mathf.Rad2Deg;
        }
        public static float SignedAngle(Vector2 from, Vector2 to) => Angle(from, to) * Mathf.Sign(from.x * to.y - from.y * to.x);
        public static Vector2 MoveTowards(Vector2 c, Vector2 t, float maxDelta)
        {
            var d = t - c; float m = d.magnitude;
            return m <= maxDelta || m == 0f ? t : c + d / m * maxDelta;
        }
        public static Vector2 ClampMagnitude(Vector2 v, float max) => v.sqrMagnitude > max * max ? v.normalized * max : v;
        public bool Equals(Vector2 o) => x == o.x && y == o.y;
        public override bool Equals(object o) => o is Vector2 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F2}, {1:F2})", x, y);
    }

    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public static Vector2Int zero => new Vector2Int(0, 0);
        public static Vector2Int one => new Vector2Int(1, 1);
        public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new Vector2Int(a.x + b.x, a.y + b.y);
        public static Vector2Int operator -(Vector2Int a, Vector2Int b) => new Vector2Int(a.x - b.x, a.y - b.y);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2Int a, Vector2Int b) => !(a == b);
        public static implicit operator Vector2(Vector2Int v) => new Vector2(v.x, v.y);
        public bool Equals(Vector2Int o) => this == o;
        public override bool Equals(object o) => o is Vector2Int v && this == v;
        public override int GetHashCode() => x * 73856093 ^ y * 19349663;
        public override string ToString() => "(" + x + ", " + y + ")";
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public float magnitude => Mathf.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() { this = normalized; }
        public void Set(float nx, float ny, float nz) { x = nx; y = ny; z = nz; }
        public void Scale(Vector3 s) { x *= s.x; y *= s.y; z *= s.z; }
        public float this[int i]
        {
            get => i == 0 ? x : i == 1 ? y : z;
            set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; }
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Magnitude(Vector3 a) => a.magnitude;
        public static float SqrMagnitude(Vector3 a) => a.sqrMagnitude;
        public static Vector3 Normalize(Vector3 a) => a.normalized;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t); }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
        public static Vector3 SlerpUnclamped(Vector3 a, Vector3 b, float t)
        {
            float ma = a.magnitude, mb = b.magnitude;
            if (ma < 1e-6f || mb < 1e-6f) return LerpUnclamped(a, b, t);
            Vector3 na = a / ma, nb = b / mb;
            float dot = Mathf.Clamp(Dot(na, nb), -1f, 1f);
            float theta = Mathf.Acos(dot);
            float m = Mathf.LerpUnclamped(ma, mb, t);
            if (theta < 1e-4f) return LerpUnclamped(na, nb, t).normalized * m;
            float s = Mathf.Sin(theta);
            return (na * (Mathf.Sin((1f - t) * theta) / s) + nb * (Mathf.Sin(t * theta) / s)) * m;
        }
        public static Vector3 MoveTowards(Vector3 c, Vector3 t, float maxDelta)
        {
            var d = t - c; float m = d.magnitude;
            return m <= maxDelta || m == 0f ? t : c + d / m * maxDelta;
        }
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z));
        public static float Angle(Vector3 from, Vector3 to)
        {
            float den = Mathf.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (den < 1e-15f) return 0f;
            return Mathf.Acos(Mathf.Clamp(Dot(from, to) / den, -1f, 1f)) * Mathf.Rad2Deg;
        }
        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis) => Angle(from, to) * Mathf.Sign(Dot(axis, Cross(from, to)));
        public static Vector3 Project(Vector3 v, Vector3 n) { float s = Dot(n, n); return s < Mathf.Epsilon ? zero : n * (Dot(v, n) / s); }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - Project(v, n);
        public static Vector3 Reflect(Vector3 d, Vector3 n) => d - 2f * Dot(n, d) * n;
        public static Vector3 ClampMagnitude(Vector3 v, float max) => v.sqrMagnitude > max * max ? v.normalized * max : v;
        public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 velocity, float smoothTime)
        {
            float vx = velocity.x, vy = velocity.y, vz = velocity.z;
            var r = new Vector3(Mathf.SmoothDamp(current.x, target.x, ref vx, smoothTime), Mathf.SmoothDamp(current.y, target.y, ref vy, smoothTime), Mathf.SmoothDamp(current.z, target.z, ref vz, smoothTime));
            velocity = new Vector3(vx, vy, vz);
            return r;
        }
        public bool Equals(Vector3 o) => x == o.x && y == o.y && z == o.z;
        public override bool Equals(object o) => o is Vector3 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F2}, {1:F2}, {2:F2})", x, y, z);
    }

    public struct Vector3Int : IEquatable<Vector3Int>
    {
        public int x, y, z;
        public Vector3Int(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3Int zero => new Vector3Int(0, 0, 0);
        public static bool operator ==(Vector3Int a, Vector3Int b) => a.x == b.x && a.y == b.y && a.z == b.z;
        public static bool operator !=(Vector3Int a, Vector3Int b) => !(a == b);
        public bool Equals(Vector3Int o) => this == o;
        public override bool Equals(object o) => o is Vector3Int v && this == v;
        public override int GetHashCode() => x * 73856093 ^ y * 19349663 ^ z * 83492791;
    }

    public struct Vector4 : IEquatable<Vector4>
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public Vector4(float x, float y, float z) { this.x = x; this.y = y; this.z = z; w = 0f; }
        public Vector4(float x, float y) { this.x = x; this.y = y; z = 0f; w = 0f; }
        public static Vector4 zero => new Vector4(0, 0, 0, 0);
        public static Vector4 one => new Vector4(1, 1, 1, 1);
        public float this[int i]
        {
            get => i == 0 ? x : i == 1 ? y : i == 2 ? z : w;
            set { if (i == 0) x = value; else if (i == 1) y = value; else if (i == 2) z = value; else w = value; }
        }
        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
        public static Vector4 operator *(Vector4 a, float d) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
        public static bool operator ==(Vector4 a, Vector4 b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
        public static bool operator !=(Vector4 a, Vector4 b) => !(a == b);
        public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0f);
        public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z);
        public static implicit operator Vector4(Vector2 v) => new Vector4(v.x, v.y, 0f, 0f);
        public static implicit operator Vector2(Vector4 v) => new Vector2(v.x, v.y);
        public bool Equals(Vector4 o) => this == o;
        public override bool Equals(object o) => o is Vector4 v && this == v;
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2) ^ (w.GetHashCode() >> 1);
    }

    public struct Quaternion : IEquatable<Quaternion>
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);

        public Quaternion normalized
        {
            get
            {
                float m = Mathf.Sqrt(x * x + y * y + z * z + w * w);
                return m < 1e-9f ? identity : new Quaternion(x / m, y / m, z / m, w / m);
            }
        }
        public void Normalize() { this = normalized; }

        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            axis = axis.normalized;
            if (axis.sqrMagnitude < 1e-12f) return identity;
            float h = degrees * Mathf.Deg2Rad * 0.5f;
            float s = Mathf.Sin(h);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(h));
        }

        /// <summary>Rotation of z degrees about Z, then x about X, then y about Y (in that order).</summary>
        public static Quaternion Euler(float x, float y, float z)
            => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);

        public Vector3 eulerAngles
        {
            get
            {
                // Inverse of Euler(): matrix = Ry * Rx * Rz.
                var m = Matrix4x4.Rotate(this);
                float sx = -m.m12;
                float ex, ey, ez;
                if (sx >= 0.99999f) { ex = 90f; ey = Mathf.Atan2(m.m01, m.m00) * Mathf.Rad2Deg; ez = 0f; }
                else if (sx <= -0.99999f) { ex = -90f; ey = Mathf.Atan2(-m.m01, m.m00) * Mathf.Rad2Deg; ez = 0f; }
                else
                {
                    ex = Mathf.Asin(sx) * Mathf.Rad2Deg;
                    ey = Mathf.Atan2(m.m02, m.m22) * Mathf.Rad2Deg;
                    ez = Mathf.Atan2(m.m10, m.m11) * Mathf.Rad2Deg;
                }
                return new Vector3(Mathf.Repeat(ex, 360f), Mathf.Repeat(ey, 360f), Mathf.Repeat(ez, 360f));
            }
            set { this = Euler(value); }
        }

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float x2 = q.x * 2f, y2 = q.y * 2f, z2 = q.z * 2f;
            float xx = q.x * x2, yy = q.y * y2, zz = q.z * z2;
            float xy = q.x * y2, xz = q.x * z2, yz = q.y * z2;
            float wx = q.w * x2, wy = q.w * y2, wz = q.w * z2;
            return new Vector3(
                (1f - (yy + zz)) * v.x + (xy - wz) * v.y + (xz + wy) * v.z,
                (xy + wz) * v.x + (1f - (xx + zz)) * v.y + (yz - wx) * v.z,
                (xz - wy) * v.x + (yz + wx) * v.y + (1f - (xx + yy)) * v.z);
        }

        public static bool operator ==(Quaternion a, Quaternion b) => Dot(a, b) > 0.999999f;
        public static bool operator !=(Quaternion a, Quaternion b) => !(a == b);
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public static Quaternion Inverse(Quaternion q)
        {
            float n = Dot(q, q);
            return n < 1e-12f ? identity : new Quaternion(-q.x / n, -q.y / n, -q.z / n, q.w / n);
        }
        public static float Angle(Quaternion a, Quaternion b)
        {
            float d = Mathf.Min(Mathf.Abs(Dot(a, b)), 1f);
            return d > 0.999999f ? 0f : Mathf.Acos(d) * 2f * Mathf.Rad2Deg;
        }

        public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
        public static Quaternion LookRotation(Vector3 forward, Vector3 up)
        {
            forward = forward.normalized;
            if (forward.sqrMagnitude < 1e-10f) return identity;
            var right = Vector3.Cross(up, forward);
            if (right.sqrMagnitude < 1e-10f)
            {
                // Forward is parallel to up: pick any perpendicular axis.
                right = Vector3.Cross(Mathf.Abs(forward.y) > 0.99f ? Vector3.forward : Vector3.up, forward);
                if (right.sqrMagnitude < 1e-10f) right = Vector3.right;
            }
            right = right.normalized;
            var u = Vector3.Cross(forward, right);
            return FromBasis(right, u, forward);
        }

        internal static Quaternion FromBasis(Vector3 r, Vector3 u, Vector3 f)
        {
            float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z;
            float tr = m00 + m11 + m22;
            Quaternion q;
            if (tr > 0f)
            {
                float s = Mathf.Sqrt(tr + 1f) * 2f;
                q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s);
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = Mathf.Sqrt(1f + m00 - m11 - m22) * 2f;
                q = new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
            }
            else if (m11 > m22)
            {
                float s = Mathf.Sqrt(1f + m11 - m00 - m22) * 2f;
                q = new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
            }
            else
            {
                float s = Mathf.Sqrt(1f + m22 - m00 - m11) * 2f;
                q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s);
            }
            return q.normalized;
        }

        public static Quaternion FromToRotation(Vector3 from, Vector3 to)
        {
            from = from.normalized; to = to.normalized;
            float d = Vector3.Dot(from, to);
            if (d > 0.999999f) return identity;
            if (d < -0.999999f)
            {
                var axis = Vector3.Cross(Vector3.right, from);
                if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(Vector3.up, from);
                return AngleAxis(180f, axis);
            }
            var c = Vector3.Cross(from, to);
            return new Quaternion(c.x, c.y, c.z, 1f + d).normalized;
        }

        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
        public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float t)
        {
            float d = Dot(a, b);
            if (d < 0f) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); d = -d; }
            if (d > 0.9995f) return LerpRaw(a, b, t);
            float theta = Mathf.Acos(Mathf.Clamp(d, -1f, 1f));
            float s = Mathf.Sin(theta);
            float wa = Mathf.Sin((1f - t) * theta) / s, wb = Mathf.Sin(t * theta) / s;
            return new Quaternion(a.x * wa + b.x * wb, a.y * wa + b.y * wb, a.z * wa + b.z * wb, a.w * wa + b.w * wb).normalized;
        }
        static Quaternion LerpRaw(Quaternion a, Quaternion b, float t)
            => new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t).normalized;
        public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
        public static Quaternion LerpUnclamped(Quaternion a, Quaternion b, float t)
        {
            if (Dot(a, b) < 0f) b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
            return LerpRaw(a, b, t);
        }
        public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDegrees)
        {
            float angle = Angle(from, to);
            return angle == 0f ? to : SlerpUnclamped(from, to, Mathf.Min(1f, maxDegrees / angle));
        }
        public static Quaternion Normalize(Quaternion q) => q.normalized;
        public bool Equals(Quaternion o) => x == o.x && y == o.y && z == o.z && w == o.w;
        public override bool Equals(object o) => o is Quaternion q && Equals(q);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2) ^ (w.GetHashCode() >> 1);
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F3}, {1:F3}, {2:F3}, {3:F3})", x, y, z, w);
    }

    /// <summary>Column-major 4x4 matrix; mRC = row R, column C.</summary>
    public struct Matrix4x4 : IEquatable<Matrix4x4>
    {
        public float m00, m10, m20, m30, m01, m11, m21, m31, m02, m12, m22, m32, m03, m13, m23, m33;

        public static Matrix4x4 identity
        {
            get { var m = new Matrix4x4(); m.m00 = m.m11 = m.m22 = m.m33 = 1f; return m; }
        }
        public static Matrix4x4 zero => new Matrix4x4();

        public Matrix4x4(Vector4 c0, Vector4 c1, Vector4 c2, Vector4 c3)
        {
            m00 = c0.x; m10 = c0.y; m20 = c0.z; m30 = c0.w;
            m01 = c1.x; m11 = c1.y; m21 = c1.z; m31 = c1.w;
            m02 = c2.x; m12 = c2.y; m22 = c2.z; m32 = c2.w;
            m03 = c3.x; m13 = c3.y; m23 = c3.z; m33 = c3.w;
        }

        public float this[int row, int col] { get => this[row + col * 4]; set => this[row + col * 4] = value; }
        public float this[int i]
        {
            get
            {
                switch (i)
                {
                    case 0: return m00; case 1: return m10; case 2: return m20; case 3: return m30;
                    case 4: return m01; case 5: return m11; case 6: return m21; case 7: return m31;
                    case 8: return m02; case 9: return m12; case 10: return m22; case 11: return m32;
                    case 12: return m03; case 13: return m13; case 14: return m23; case 15: return m33;
                    default: throw new IndexOutOfRangeException();
                }
            }
            set
            {
                switch (i)
                {
                    case 0: m00 = value; break; case 1: m10 = value; break; case 2: m20 = value; break; case 3: m30 = value; break;
                    case 4: m01 = value; break; case 5: m11 = value; break; case 6: m21 = value; break; case 7: m31 = value; break;
                    case 8: m02 = value; break; case 9: m12 = value; break; case 10: m22 = value; break; case 11: m32 = value; break;
                    case 12: m03 = value; break; case 13: m13 = value; break; case 14: m23 = value; break; case 15: m33 = value; break;
                    default: throw new IndexOutOfRangeException();
                }
            }
        }

        public Vector4 GetColumn(int c) => new Vector4(this[0, c], this[1, c], this[2, c], this[3, c]);
        public Vector4 GetRow(int r) => new Vector4(this[r, 0], this[r, 1], this[r, 2], this[r, 3]);
        public void SetColumn(int c, Vector4 v) { this[0, c] = v.x; this[1, c] = v.y; this[2, c] = v.z; this[3, c] = v.w; }
        public void SetRow(int r, Vector4 v) { this[r, 0] = v.x; this[r, 1] = v.y; this[r, 2] = v.z; this[r, 3] = v.w; }

        public static Matrix4x4 Rotate(Quaternion q)
        {
            float x2 = q.x * 2f, y2 = q.y * 2f, z2 = q.z * 2f;
            float xx = q.x * x2, yy = q.y * y2, zz = q.z * z2;
            float xy = q.x * y2, xz = q.x * z2, yz = q.y * z2;
            float wx = q.w * x2, wy = q.w * y2, wz = q.w * z2;
            var m = identity;
            m.m00 = 1f - (yy + zz); m.m01 = xy - wz; m.m02 = xz + wy;
            m.m10 = xy + wz; m.m11 = 1f - (xx + zz); m.m12 = yz - wx;
            m.m20 = xz - wy; m.m21 = yz + wx; m.m22 = 1f - (xx + yy);
            return m;
        }
        public static Matrix4x4 Translate(Vector3 v) { var m = identity; m.m03 = v.x; m.m13 = v.y; m.m23 = v.z; return m; }
        public static Matrix4x4 Scale(Vector3 v) { var m = identity; m.m00 = v.x; m.m11 = v.y; m.m22 = v.z; return m; }
        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s)
        {
            var m = Rotate(q);
            m.m00 *= s.x; m.m10 *= s.x; m.m20 *= s.x;
            m.m01 *= s.y; m.m11 *= s.y; m.m21 *= s.y;
            m.m02 *= s.z; m.m12 *= s.z; m.m22 *= s.z;
            m.m03 = pos.x; m.m13 = pos.y; m.m23 = pos.z;
            return m;
        }
        public void SetTRS(Vector3 pos, Quaternion q, Vector3 s) { this = TRS(pos, q, s); }

        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            var r = new Matrix4x4();
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                    r[row, col] = a[row, 0] * b[0, col] + a[row, 1] * b[1, col] + a[row, 2] * b[2, col] + a[row, 3] * b[3, col];
            return r;
        }
        public static Vector4 operator *(Matrix4x4 m, Vector4 v) => new Vector4(
            m.m00 * v.x + m.m01 * v.y + m.m02 * v.z + m.m03 * v.w,
            m.m10 * v.x + m.m11 * v.y + m.m12 * v.z + m.m13 * v.w,
            m.m20 * v.x + m.m21 * v.y + m.m22 * v.z + m.m23 * v.w,
            m.m30 * v.x + m.m31 * v.y + m.m32 * v.z + m.m33 * v.w);

        public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(
            m00 * p.x + m01 * p.y + m02 * p.z + m03,
            m10 * p.x + m11 * p.y + m12 * p.z + m13,
            m20 * p.x + m21 * p.y + m22 * p.z + m23);
        public Vector3 MultiplyPoint(Vector3 p)
        {
            var r = MultiplyPoint3x4(p);
            float w = m30 * p.x + m31 * p.y + m32 * p.z + m33;
            return Mathf.Abs(w) > 1e-9f && w != 1f ? r / w : r;
        }
        public Vector3 MultiplyVector(Vector3 v) => new Vector3(
            m00 * v.x + m01 * v.y + m02 * v.z,
            m10 * v.x + m11 * v.y + m12 * v.z,
            m20 * v.x + m21 * v.y + m22 * v.z);

        public Matrix4x4 transpose
        {
            get
            {
                var r = new Matrix4x4();
                for (int row = 0; row < 4; row++) for (int col = 0; col < 4; col++) r[row, col] = this[col, row];
                return r;
            }
        }

        /// <summary>Determinant of the upper-left 3x3 (sign tells whether the transform mirrors).</summary>
        public float Determinant3x3 =>
            m00 * (m11 * m22 - m12 * m21) - m01 * (m10 * m22 - m12 * m20) + m02 * (m10 * m21 - m11 * m20);

        public float determinant
        {
            get
            {
                double a00 = m00, a01 = m01, a02 = m02, a03 = m03, a10 = m10, a11 = m11, a12 = m12, a13 = m13;
                double a20 = m20, a21 = m21, a22 = m22, a23 = m23, a30 = m30, a31 = m31, a32 = m32, a33 = m33;
                double b00 = a00 * a11 - a01 * a10, b01 = a00 * a12 - a02 * a10, b02 = a00 * a13 - a03 * a10;
                double b03 = a01 * a12 - a02 * a11, b04 = a01 * a13 - a03 * a11, b05 = a02 * a13 - a03 * a12;
                double b06 = a20 * a31 - a21 * a30, b07 = a20 * a32 - a22 * a30, b08 = a20 * a33 - a23 * a30;
                double b09 = a21 * a32 - a22 * a31, b10 = a21 * a33 - a23 * a31, b11 = a22 * a33 - a23 * a32;
                return (float)(b00 * b11 - b01 * b10 + b02 * b09 + b03 * b08 - b04 * b07 + b05 * b06);
            }
        }

        public Matrix4x4 inverse
        {
            get
            {
                double a00 = m00, a01 = m01, a02 = m02, a03 = m03, a10 = m10, a11 = m11, a12 = m12, a13 = m13;
                double a20 = m20, a21 = m21, a22 = m22, a23 = m23, a30 = m30, a31 = m31, a32 = m32, a33 = m33;
                double b00 = a00 * a11 - a01 * a10, b01 = a00 * a12 - a02 * a10, b02 = a00 * a13 - a03 * a10;
                double b03 = a01 * a12 - a02 * a11, b04 = a01 * a13 - a03 * a11, b05 = a02 * a13 - a03 * a12;
                double b06 = a20 * a31 - a21 * a30, b07 = a20 * a32 - a22 * a30, b08 = a20 * a33 - a23 * a30;
                double b09 = a21 * a32 - a22 * a31, b10 = a21 * a33 - a23 * a31, b11 = a22 * a33 - a23 * a32;
                double det = b00 * b11 - b01 * b10 + b02 * b09 + b03 * b08 - b04 * b07 + b05 * b06;
                if (Math.Abs(det) < 1e-30) return zero;
                double inv = 1.0 / det;
                var r = new Matrix4x4();
                r.m00 = (float)((a11 * b11 - a12 * b10 + a13 * b09) * inv);
                r.m01 = (float)((-a01 * b11 + a02 * b10 - a03 * b09) * inv);
                r.m02 = (float)((a31 * b05 - a32 * b04 + a33 * b03) * inv);
                r.m03 = (float)((-a21 * b05 + a22 * b04 - a23 * b03) * inv);
                r.m10 = (float)((-a10 * b11 + a12 * b08 - a13 * b07) * inv);
                r.m11 = (float)((a00 * b11 - a02 * b08 + a03 * b07) * inv);
                r.m12 = (float)((-a30 * b05 + a32 * b02 - a33 * b01) * inv);
                r.m13 = (float)((a20 * b05 - a22 * b02 + a23 * b01) * inv);
                r.m20 = (float)((a10 * b10 - a11 * b08 + a13 * b06) * inv);
                r.m21 = (float)((-a00 * b10 + a01 * b08 - a03 * b06) * inv);
                r.m22 = (float)((a30 * b04 - a31 * b02 + a33 * b00) * inv);
                r.m23 = (float)((-a20 * b04 + a21 * b02 - a23 * b00) * inv);
                r.m30 = (float)((-a10 * b09 + a11 * b07 - a12 * b06) * inv);
                r.m31 = (float)((a00 * b09 - a01 * b07 + a02 * b06) * inv);
                r.m32 = (float)((-a30 * b03 + a31 * b01 - a32 * b00) * inv);
                r.m33 = (float)((a20 * b03 - a21 * b01 + a22 * b00) * inv);
                return r;
            }
        }
        public static Matrix4x4 Inverse(Matrix4x4 m) => m.inverse;

        public Vector3 lossyScale => new Vector3(
            new Vector3(m00, m10, m20).magnitude * (Determinant3x3 < 0f ? -1f : 1f),
            new Vector3(m01, m11, m21).magnitude,
            new Vector3(m02, m12, m22).magnitude);

        public Quaternion rotation
        {
            get
            {
                Vector3 r = new Vector3(m00, m10, m20), u = new Vector3(m01, m11, m21), f = new Vector3(m02, m12, m22);
                if (Determinant3x3 < 0f) r = -r;
                if (f.sqrMagnitude < 1e-12f || u.sqrMagnitude < 1e-12f) return Quaternion.identity;
                return Quaternion.LookRotation(f, u);
            }
        }

        public static bool operator ==(Matrix4x4 a, Matrix4x4 b) { for (int i = 0; i < 16; i++) if (a[i] != b[i]) return false; return true; }
        public static bool operator !=(Matrix4x4 a, Matrix4x4 b) => !(a == b);
        public bool Equals(Matrix4x4 o) => this == o;
        public override bool Equals(object o) => o is Matrix4x4 m && this == m;
        public override int GetHashCode() { int h = 17; for (int i = 0; i < 16; i++) h = h * 31 + this[i].GetHashCode(); return h; }
    }

    public struct Color : IEquatable<Color>
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1f; }
        public static Color white => new Color(1, 1, 1, 1);
        public static Color black => new Color(0, 0, 0, 1);
        public static Color clear => new Color(0, 0, 0, 0);
        public static Color red => new Color(1, 0, 0, 1);
        public static Color green => new Color(0, 1, 0, 1);
        public static Color blue => new Color(0, 0, 1, 1);
        public static Color yellow => new Color(1, 0.92f, 0.016f, 1);
        public static Color cyan => new Color(0, 1, 1, 1);
        public static Color magenta => new Color(1, 0, 1, 1);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f, 1);
        public static Color grey => new Color(0.5f, 0.5f, 0.5f, 1);
        public float grayscale => 0.299f * r + 0.587f * g + 0.114f * b;
        public float maxColorComponent => Mathf.Max(Mathf.Max(r, g), b);
        public Color linear => new Color(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), a);
        public Color gamma => new Color(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), a);
        public float this[int i]
        {
            get => i == 0 ? r : i == 1 ? g : i == 2 ? b : a;
            set { if (i == 0) r = value; else if (i == 1) g = value; else if (i == 2) b = value; else a = value; }
        }
        public static Color operator +(Color x, Color y) => new Color(x.r + y.r, x.g + y.g, x.b + y.b, x.a + y.a);
        public static Color operator -(Color x, Color y) => new Color(x.r - y.r, x.g - y.g, x.b - y.b, x.a - y.a);
        public static Color operator *(Color x, Color y) => new Color(x.r * y.r, x.g * y.g, x.b * y.b, x.a * y.a);
        public static Color operator *(Color x, float d) => new Color(x.r * d, x.g * d, x.b * d, x.a * d);
        public static Color operator *(float d, Color x) => new Color(x.r * d, x.g * d, x.b * d, x.a * d);
        public static Color operator /(Color x, float d) => new Color(x.r / d, x.g / d, x.b / d, x.a / d);
        public static bool operator ==(Color x, Color y) => (Vector4)x == (Vector4)y;
        public static bool operator !=(Color x, Color y) => !(x == y);
        public static implicit operator Vector4(Color c) => new Vector4(c.r, c.g, c.b, c.a);
        public static implicit operator Color(Vector4 v) => new Color(v.x, v.y, v.z, v.w);
        public static Color Lerp(Color x, Color y, float t) { t = Mathf.Clamp01(t); return LerpUnclamped(x, y, t); }
        public static Color LerpUnclamped(Color x, Color y, float t) => new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);

        public static Color HSVToRGB(float h, float s, float v) => HSVToRGB(h, s, v, true);
        public static Color HSVToRGB(float h, float s, float v, bool hdr)
        {
            h = Mathf.Repeat(h, 1f);
            if (s <= 0f) return new Color(v, v, v, 1f);
            float hh = h * 6f;
            int i = Mathf.FloorToInt(hh) % 6;
            float f = hh - Mathf.Floor(hh);
            float p = v * (1f - s), q = v * (1f - s * f), t = v * (1f - s * (1f - f));
            Color c;
            switch (i)
            {
                case 0: c = new Color(v, t, p); break;
                case 1: c = new Color(q, v, p); break;
                case 2: c = new Color(p, v, t); break;
                case 3: c = new Color(p, q, v); break;
                case 4: c = new Color(t, p, v); break;
                default: c = new Color(v, p, q); break;
            }
            if (!hdr) { c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); }
            return c;
        }
        public static void RGBToHSV(Color c, out float h, out float s, out float v)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            v = max;
            float d = max - min;
            s = max <= 0f ? 0f : d / max;
            if (d <= 0f) { h = 0f; return; }
            if (max == c.r) h = (c.g - c.b) / d + (c.g < c.b ? 6f : 0f);
            else if (max == c.g) h = (c.b - c.r) / d + 2f;
            else h = (c.r - c.g) / d + 4f;
            h /= 6f;
        }
        public bool Equals(Color o) => r == o.r && g == o.g && b == o.b && a == o.a;
        public override bool Equals(object o) => o is Color c && Equals(c);
        public override int GetHashCode() => ((Vector4)this).GetHashCode();
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "RGBA({0:F3}, {1:F3}, {2:F3}, {3:F3})", r, g, b, a);
    }

    public struct Color32 : IEquatable<Color32>
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) => new Color32(
            (byte)Mathf.Round(Mathf.Clamp01(c.r) * 255f), (byte)Mathf.Round(Mathf.Clamp01(c.g) * 255f),
            (byte)Mathf.Round(Mathf.Clamp01(c.b) * 255f), (byte)Mathf.Round(Mathf.Clamp01(c.a) * 255f));
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static Color32 Lerp(Color32 x, Color32 y, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32((byte)(x.r + (y.r - x.r) * t), (byte)(x.g + (y.g - x.g) * t), (byte)(x.b + (y.b - x.b) * t), (byte)(x.a + (y.a - x.a) * t));
        }
        public bool Equals(Color32 o) => r == o.r && g == o.g && b == o.b && a == o.a;
        public override bool Equals(object o) => o is Color32 c && Equals(c);
        public override int GetHashCode() => (r << 24) | (g << 16) | (b << 8) | a;
    }

    public struct Rect : IEquatable<Rect>
    {
        float mx, my, mw, mh;
        public Rect(float x, float y, float width, float height) { mx = x; my = y; mw = width; mh = height; }
        public Rect(Vector2 position, Vector2 size) { mx = position.x; my = position.y; mw = size.x; mh = size.y; }
        public static Rect zero => new Rect(0, 0, 0, 0);
        public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax) => new Rect(xmin, ymin, xmax - xmin, ymax - ymin);
        public float x { get => mx; set => mx = value; }
        public float y { get => my; set => my = value; }
        public float width { get => mw; set => mw = value; }
        public float height { get => mh; set => mh = value; }
        public float xMin { get => mx; set { float old = xMax; mx = value; mw = old - mx; } }
        public float yMin { get => my; set { float old = yMax; my = value; mh = old - my; } }
        public float xMax { get => mx + mw; set => mw = value - mx; }
        public float yMax { get => my + mh; set => mh = value - my; }
        public Vector2 position { get => new Vector2(mx, my); set { mx = value.x; my = value.y; } }
        public Vector2 size { get => new Vector2(mw, mh); set { mw = value.x; mh = value.y; } }
        public Vector2 center { get => new Vector2(mx + mw * 0.5f, my + mh * 0.5f); set { mx = value.x - mw * 0.5f; my = value.y - mh * 0.5f; } }
        public Vector2 min { get => new Vector2(xMin, yMin); set { xMin = value.x; yMin = value.y; } }
        public Vector2 max { get => new Vector2(xMax, yMax); set { xMax = value.x; yMax = value.y; } }
        public bool Contains(Vector2 p) => p.x >= xMin && p.x < xMax && p.y >= yMin && p.y < yMax;
        public bool Contains(Vector3 p) => p.x >= xMin && p.x < xMax && p.y >= yMin && p.y < yMax;
        public bool Overlaps(Rect o) => o.xMax > xMin && o.xMin < xMax && o.yMax > yMin && o.yMin < yMax;
        public static bool operator ==(Rect a, Rect b) => a.mx == b.mx && a.my == b.my && a.mw == b.mw && a.mh == b.mh;
        public static bool operator !=(Rect a, Rect b) => !(a == b);
        public bool Equals(Rect o) => this == o;
        public override bool Equals(object o) => o is Rect r && this == r;
        public override int GetHashCode() => mx.GetHashCode() ^ (mw.GetHashCode() << 2) ^ (my.GetHashCode() >> 2) ^ (mh.GetHashCode() >> 1);
    }

    public struct RectInt
    {
        public int x, y, width, height;
        public RectInt(int x, int y, int width, int height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public int xMin => x; public int yMin => y; public int xMax => x + width; public int yMax => y + height;
    }

    public struct Bounds : IEquatable<Bounds>
    {
        Vector3 c, e;
        public Bounds(Vector3 center, Vector3 size) { c = center; e = size * 0.5f; }
        public Vector3 center { get => c; set => c = value; }
        public Vector3 size { get => e * 2f; set => e = value * 0.5f; }
        public Vector3 extents { get => e; set => e = value; }
        public Vector3 min { get => c - e; set => SetMinMax(value, max); }
        public Vector3 max { get => c + e; set => SetMinMax(min, value); }
        public void SetMinMax(Vector3 mn, Vector3 mx) { e = (mx - mn) * 0.5f; c = mn + e; }
        public void Encapsulate(Vector3 p) => SetMinMax(Vector3.Min(min, p), Vector3.Max(max, p));
        public void Encapsulate(Bounds b) { Encapsulate(b.min); Encapsulate(b.max); }
        public void Expand(float amount) { e += new Vector3(amount, amount, amount) * 0.5f; }
        public void Expand(Vector3 amount) { e += amount * 0.5f; }
        public bool Contains(Vector3 p) => p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z;
        public bool Intersects(Bounds b) => min.x <= b.max.x && max.x >= b.min.x && min.y <= b.max.y && max.y >= b.min.y && min.z <= b.max.z && max.z >= b.min.z;
        public Vector3 ClosestPoint(Vector3 p) => Vector3.Max(min, Vector3.Min(max, p));
        public float SqrDistance(Vector3 p) => (ClosestPoint(p) - p).sqrMagnitude;
        public static bool operator ==(Bounds a, Bounds b) => a.c == b.c && a.e == b.e;
        public static bool operator !=(Bounds a, Bounds b) => !(a == b);
        public bool Equals(Bounds o) => this == o;
        public override bool Equals(object o) => o is Bounds b && this == b;
        public override int GetHashCode() => c.GetHashCode() ^ (e.GetHashCode() << 2);
    }

    public struct Ray
    {
        public Vector3 origin, direction;
        public Ray(Vector3 origin, Vector3 direction) { this.origin = origin; this.direction = direction.normalized; }
        public Vector3 GetPoint(float d) => origin + direction * d;
    }

    public struct Plane
    {
        public Vector3 normal; public float distance;
        public Plane(Vector3 inNormal, Vector3 inPoint) { normal = inNormal.normalized; distance = -Vector3.Dot(normal, inPoint); }
        public bool Raycast(Ray ray, out float enter)
        {
            float vdot = Vector3.Dot(ray.direction, normal);
            float ndot = -Vector3.Dot(ray.origin, normal) - distance;
            if (Mathf.Abs(vdot) < 1e-6f) { enter = 0f; return false; }
            enter = ndot / vdot;
            return enter > 0f;
        }
    }

    public static class Random
    {
        public struct State { public uint s; }
        static uint s = 0x12345678;
        public static State state { get => new State { s = s }; set => s = value.s == 0 ? 0x12345678 : value.s; }
        public static void InitState(int seed) { s = (uint)seed * 2654435761u + 1u; if (s == 0) s = 0x12345678; }
        static uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        public static float value => (Next() & 0xFFFFFF) / (float)0x1000000;
        public static float Range(float min, float max) => min + (max - min) * value;
        public static int Range(int min, int max) => max <= min ? min : min + (int)(Next() % (uint)(max - min));
        public static Vector2 insideUnitCircle
        {
            get { float a = value * Mathf.PI * 2f, r = Mathf.Sqrt(value); return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
        }
        public static Vector3 onUnitSphere
        {
            get
            {
                float z = value * 2f - 1f, a = value * Mathf.PI * 2f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }
        }
        public static Vector3 insideUnitSphere => onUnitSphere * Mathf.Pow(value, 1f / 3f);
        public static Quaternion rotation => Quaternion.Euler(value * 360f, value * 360f, value * 360f);
        public static Color ColorHSV() => Color.HSVToRGB(value, value, value);
        public static Color ColorHSV(float hMin, float hMax, float sMin, float sMax, float vMin, float vMax)
            => Color.HSVToRGB(Range(hMin, hMax), Range(sMin, sMax), Range(vMin, vMax));
    }
}
