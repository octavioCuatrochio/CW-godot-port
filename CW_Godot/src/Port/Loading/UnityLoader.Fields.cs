using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	public static partial class UnityLoader
	{
		// ------------------------------------------------------------ MonoBehaviour fields (Unity serialization rules)
		static readonly Dictionary<Type, FieldInfo[]> s_Ser = new();
		static FieldInfo[] SerializedFields(Type t)
		{
			if (s_Ser.TryGetValue(t, out var r)) return r;
			var list = new List<FieldInfo>();
			for (var x = t; x != null && x != typeof(MonoBehaviour) && x != typeof(Object) && x != typeof(object); x = x.BaseType)
				foreach (var f in x.GetFields(BF | BindingFlags.DeclaredOnly))
				{
					if (f.IsStatic || f.IsInitOnly || f.IsLiteral || f.IsNotSerialized) continue;
					if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null) continue;
					list.Add(f);
				}
			return s_Ser[t] = list.ToArray();
		}
		static void ReadFields(object target, JVal d, Ctx ctx)
		{
			foreach (var f in SerializedFields(target.GetType()))
			{
				if (!d.TryGetProperty(f.Name, out var v)) continue;
				try { f.SetValue(target, ToGodotSpace(f, Convert(v, f.FieldType, ctx, f.GetValue(target)))); }
				catch (Exception ex) { CW.Port.Log.Warning($"field {target.GetType().Name}.{f.Name}: {ex.Message}"); }
			}
		}
		// REWRITE 4.1b-2: serialized game fields hold Unity-space values; by meaning (the fields the data uses):
		static readonly HashSet<string> s_PointFields = new() { "rootPositionCorrect", "pos", "Target", "moveDirection", "offset", "UpperLeft", "LowerRight", "A", "B",
			"Position", "Upward", "Right", "Positins", "Normals", "vertices", "normals", "Shift", "AimDelta", "InitialLocalPosition", "point", "Normal", "velocity", "moveDir", "wind" };
		static readonly HashSet<string> s_EulerFields = new() { "euler", "rootRotationCorrect" };
		static readonly HashSet<string> s_SizeFields = new() { "RandomScale", "_mapSize", "Scale" };
		static readonly HashSet<string> s_WarnedFields = new();
		static object ToGodotSpace(System.Reflection.FieldInfo f, object value)
		{
			string n = f.Name;
			switch (value)
			{
				case Vector3 v3:
					if (s_EulerFields.Contains(n)) return v3;   // Euler angles stay in Unity's convention: Quaternion.Euler/eulerAngles carry the mirror
					if (s_PointFields.Contains(n)) return CW.Port.UnitySpace.Point(v3);
					if (!s_SizeFields.Contains(n) && s_WarnedFields.Add(f.DeclaringType?.Name + "." + n)) CW.Port.Log.Warning($"[space] serialized Vector3 {f.DeclaringType?.Name}.{n}: meaning unknown, kept as is");
					return v3;
				case Vector3[] arr when s_PointFields.Contains(n):
					return arr.Select(CW.Port.UnitySpace.Point).ToArray();
				case Quaternion q:
					return CW.Port.UnitySpace.Rotation(q);
			}
			return value;
		}
		static object Convert(JVal v, Type t, Ctx ctx, object existing = null)
		{
			if (t == typeof(string)) return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Null ? "" : v.GetRawText();
			if (t == typeof(bool)) return Num(v) != 0;
			if (t.IsEnum) return Enum.ToObject(t, (long)Num(v));
			if (t == typeof(int)) return unchecked((int)(long)Num(v));
			if (t == typeof(float)) return (float)Num(v);
			if (t == typeof(double)) return Num(v);
			if (t == typeof(long)) return (long)Num(v);
			if (t == typeof(uint)) return unchecked((uint)(long)Num(v));
			if (t == typeof(short)) return (short)Num(v);
			if (t == typeof(byte)) return (byte)Num(v);
			if (t == typeof(char)) return (char)(int)Num(v);
			if (t == typeof(Vector2)) return new Vector2(F(v, "x"), F(v, "y"));
			if (t == typeof(Vector3)) return V3(v);
			if (t == typeof(Vector4)) return V4(v);
			if (t == typeof(Quaternion)) return Q(v);
			if (t == typeof(Color)) return C(v);
			if (t == typeof(Color32)) { if (v.TryGetProperty("rgba", out var rgba)) { uint u = (uint)Num(rgba); return new Color32((byte)(u & 255), (byte)(u >> 8 & 255), (byte)(u >> 16 & 255), (byte)(u >> 24 & 255)); } return (Color32)C(v); }
			if (t == typeof(Rect)) return new Rect(F(v, "x"), F(v, "y"), F(v, "width"), F(v, "height"));
			if (t == typeof(LayerMask)) return (LayerMask)(int)Num(v.GetProperty("m_Bits"));
			if (t == typeof(AnimationCurve)) return Curve(v);
			if (t == typeof(UiStyle)) return Style(v, ctx);
			if (t == typeof(RectOffset)) return new RectOffset(I(v, "m_Left"), I(v, "m_Right"), I(v, "m_Top"), I(v, "m_Bottom"));
			if (typeof(Object).IsAssignableFrom(t)) return Ref(v, t, ctx);
			if (t.IsArray)
			{
				var et = t.GetElementType();
				if (v.ValueKind == JsonValueKind.String && (et == typeof(byte) || et == typeof(int) || et == typeof(float))) return HexArray(v.GetString(), et);
				if (v.ValueKind != JsonValueKind.Array) return Array.CreateInstance(et, 0);
				var arr = Array.CreateInstance(et, v.GetArrayLength()); int i = 0;
				foreach (var e in v.EnumerateArray()) arr.SetValue(Convert(e, et, ctx), i++);
				return arr;
			}
			if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))
			{
				var et = t.GetGenericArguments()[0]; var l = (IList)Activator.CreateInstance(t);
				if (v.ValueKind == JsonValueKind.Array) foreach (var e in v.EnumerateArray()) l.Add(Convert(e, et, ctx));
				return l;
			}
			// [Serializable] class/struct: nested fields
			if (v.ValueKind == JsonValueKind.Object)
			{
				object o = existing ?? (t.IsValueType ? Activator.CreateInstance(t) : (t.GetConstructor(BF, null, Type.EmptyTypes, null)?.Invoke(null) ?? System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t)));
				ReadFields(o, v, ctx);
				return o;
			}
			return existing;
		}
		static Array HexArray(string hex, Type et)
		{
			int size = et == typeof(byte) ? 1 : 4; int n = hex.Length / 2 / size; var a = Array.CreateInstance(et, n);
			for (int i = 0; i < n; i++)
			{
				byte[] b = new byte[size]; for (int k = 0; k < size; k++) b[k] = byte.Parse(hex.Substring((i * size + k) * 2, 2), NumberStyles.HexNumber);
				a.SetValue(et == typeof(byte) ? b[0] : et == typeof(int) ? BitConverter.ToInt32(b, 0) : (object)BitConverter.ToSingle(b, 0), i);
			}
			return a;
		}

	}
}
