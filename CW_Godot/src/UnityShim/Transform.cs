using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
	public enum Space { World = 0, Self = 1 }

	/// Unity Transform in UNITY space. Source of truth for game logic; pushed to the bound Godot node
	/// (Node3D, or a Skeleton3D bone) with the x-mirror conversion  p' = (-x,y,z), q' = (x,-y,-z,w).
	public class Transform : Component, IEnumerable
	{
		internal Vector3 m_LocalPosition = Vector3.zero;
		internal Quaternion m_LocalRotation = Quaternion.identity;
		internal Vector3 m_LocalScale = Vector3.one;
		internal Transform m_Parent;
		internal readonly List<Transform> m_Children = new();
		// Godot binding
		internal Godot.Node3D m_Node;
		internal Godot.Skeleton3D m_Skeleton; internal int m_Bone = -1;
		internal bool m_DirtyGodot = true;
		static int s_Version;  // bumps on any change, invalidates world caches
		int m_CacheVersion = -1; Matrix4x4 m_CacheL2W; Quaternion m_CacheRot;

		void Changed() { s_Version++; MarkGodotDirty(); }
		void MarkGodotDirty() { if (!m_DirtyGodot) { m_DirtyGodot = true; UnityRuntime.MarkTransformDirty(this); } else UnityRuntime.MarkTransformDirty(this); }

		public Vector3 localPosition { get => m_LocalPosition; set { m_LocalPosition = value; Changed(); } }
		public Quaternion localRotation { get => m_LocalRotation; set { m_LocalRotation = value; Changed(); } }
		public Vector3 localScale { get => m_LocalScale; set { m_LocalScale = value; Changed(); } }
		public Vector3 localEulerAngles { get => m_LocalRotation.eulerAngles; set { m_LocalRotation = Quaternion.Euler(value); Changed(); } }

		void UpdateCache()
		{
			if (m_CacheVersion == s_Version) return;
			Matrix4x4 local = Matrix4x4.TRS(m_LocalPosition, m_LocalRotation, m_LocalScale);
			if (m_Parent != null) { m_Parent.UpdateCache(); m_CacheL2W = m_Parent.m_CacheL2W * local; m_CacheRot = m_Parent.m_CacheRot * m_LocalRotation; }
			else { m_CacheL2W = local; m_CacheRot = m_LocalRotation; }
			m_CacheVersion = s_Version;
		}
		public Matrix4x4 localToWorldMatrix { get { UpdateCache(); return m_CacheL2W; } }
		public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;
		public Vector3 position
		{
			get { UpdateCache(); return new Vector3(m_CacheL2W.m03, m_CacheL2W.m13, m_CacheL2W.m23); }
			set { m_LocalPosition = m_Parent == null ? value : m_Parent.InverseTransformPoint(value); Changed(); }
		}
		public Quaternion rotation
		{
			get { UpdateCache(); return m_CacheRot; }
			set { m_LocalRotation = m_Parent == null ? value : Quaternion.Inverse(m_Parent.rotation) * value; Changed(); }
		}
		public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); }
		public Vector3 lossyScale
		{
			get { UpdateCache(); Vector3 s = m_LocalScale; for (var p = m_Parent; p != null; p = p.m_Parent) s = Vector3.Scale(s, p.m_LocalScale); return s; }
		}
		public Vector3 right { get => rotation * Vector3.right; set => rotation = Quaternion.FromToRotation(Vector3.right, value); }
		public Vector3 up { get => rotation * Vector3.up; set => rotation = Quaternion.FromToRotation(Vector3.up, value); }
		public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }

		public Transform parent { get => m_Parent; set => SetParent(value, true); }
		public void SetParent(Transform p) => SetParent(p, true);
		public void SetParent(Transform p, bool worldPositionStays)
		{
			if (p == m_Parent) return;
			Vector3 wp = default; Quaternion wr = default; Vector3 ws = default;
			if (worldPositionStays) { wp = position; wr = rotation; ws = lossyScale; }
			m_Parent?.m_Children.Remove(this);
			m_Parent = p;
			p?.m_Children.Add(this);
			if (worldPositionStays)
			{
				m_LocalPosition = p == null ? wp : p.InverseTransformPoint(wp);
				m_LocalRotation = p == null ? wr : Quaternion.Inverse(p.rotation) * wr;
				if (p != null) { Vector3 ps = p.lossyScale; m_LocalScale = new Vector3(ps.x != 0 ? ws.x / ps.x : 0, ps.y != 0 ? ws.y / ps.y : 0, ps.z != 0 ? ws.z / ps.z : 0); } else m_LocalScale = ws;
			}
			Changed();
			UnityRuntime.OnReparented(this);
		}
		public Transform root { get { var t = this; while (t.m_Parent != null) t = t.m_Parent; return t; } }
		public int childCount => m_Children.Count;
		public Transform GetChild(int index) => m_Children[index];
		public int GetSiblingIndex() => m_Parent == null ? 0 : m_Parent.m_Children.IndexOf(this);
		public void SetAsFirstSibling() { if (m_Parent == null) return; m_Parent.m_Children.Remove(this); m_Parent.m_Children.Insert(0, this); }
		public void SetAsLastSibling() { if (m_Parent == null) return; m_Parent.m_Children.Remove(this); m_Parent.m_Children.Add(this); }
		public void DetachChildren() { foreach (var c in m_Children.ToArray()) c.parent = null; }
		public bool IsChildOf(Transform p) { for (var t = this; t != null; t = t.m_Parent) if (t == p) return true; return false; }
		public IEnumerator GetEnumerator() => m_Children.ToList().GetEnumerator();
		/// Unity Find: path relative to this transform, '/' separated, direct name match per level.
		public Transform Find(string name)
		{
			if (string.IsNullOrEmpty(name)) return null;
			Transform t = this;
			foreach (var part in name.Split('/'))
			{
				if (part.Length == 0) continue;
				Transform next = null;
				foreach (var c in t.m_Children) if (c.gameObject.name == part) { next = c; break; }
				if (next == null) return null; t = next;
			}
			return t;
		}
		public Transform FindChild(string name) => Find(name);

		public Vector3 TransformPoint(Vector3 p) => localToWorldMatrix.MultiplyPoint3x4(p);
		public Vector3 TransformPoint(float x, float y, float z) => TransformPoint(new Vector3(x, y, z));
		public Vector3 InverseTransformPoint(Vector3 p) => worldToLocalMatrix.MultiplyPoint3x4(p);
		public Vector3 InverseTransformPoint(float x, float y, float z) => InverseTransformPoint(new Vector3(x, y, z));
		public Vector3 TransformDirection(Vector3 d) => rotation * d;
		public Vector3 TransformDirection(float x, float y, float z) => TransformDirection(new Vector3(x, y, z));
		public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d;
		public Vector3 InverseTransformDirection(float x, float y, float z) => InverseTransformDirection(new Vector3(x, y, z));
		public Vector3 TransformVector(Vector3 v) => localToWorldMatrix.MultiplyVector(v);
		public Vector3 InverseTransformVector(Vector3 v) => worldToLocalMatrix.MultiplyVector(v);

		public void Translate(Vector3 translation) => Translate(translation, Space.Self);
		public void Translate(Vector3 translation, Space relativeTo) { if (relativeTo == Space.World) position += translation; else position += TransformDirection(translation); }
		public void Translate(float x, float y, float z) => Translate(new Vector3(x, y, z), Space.Self);
		public void Translate(float x, float y, float z, Space relativeTo) => Translate(new Vector3(x, y, z), relativeTo);
		public void Translate(Vector3 translation, Transform relativeTo) { if (relativeTo) position += relativeTo.TransformDirection(translation); else position += translation; }
		public void Rotate(Vector3 eulers, Space relativeTo = Space.Self)
		{
			Quaternion q = Quaternion.Euler(eulers.x, eulers.y, eulers.z);
			if (relativeTo == Space.Self) localRotation = localRotation * q;
			else rotation = rotation * (Quaternion.Inverse(rotation) * q * rotation);
		}
		public void Rotate(float xAngle, float yAngle, float zAngle, Space relativeTo = Space.Self) => Rotate(new Vector3(xAngle, yAngle, zAngle), relativeTo);
		public void Rotate(Vector3 axis, float angle, Space relativeTo = Space.Self)
		{
			if (relativeTo == Space.Self) RotateAroundInternal(TransformDirection(axis), angle * Mathf.Deg2Rad);
			else RotateAroundInternal(axis, angle * Mathf.Deg2Rad);
		}
		void RotateAroundInternal(Vector3 worldAxis, float rad) { Vector3 a = worldAxis.normalized; if (a.sqrMagnitude < 1e-12f) return; rotation = Quaternion.AngleAxis(rad * Mathf.Rad2Deg, a) * rotation; }
		public void RotateAround(Vector3 point, Vector3 axis, float angle)
		{
			Vector3 worldPos = position; Quaternion q = Quaternion.AngleAxis(angle, axis);
			Vector3 dif = worldPos - point; dif = q * dif; worldPos = point + dif; position = worldPos;
			RotateAroundInternal(axis, angle * Mathf.Deg2Rad);
		}
		public void RotateAroundLocal(Vector3 axis, float angle) => RotateAroundInternal(TransformDirection(axis), angle * Mathf.Deg2Rad);
		public void LookAt(Transform target) => LookAt(target, Vector3.up);
		public void LookAt(Transform target, Vector3 worldUp) { if (target) LookAt(target.position, worldUp); }
		public void LookAt(Vector3 worldPosition) => LookAt(worldPosition, Vector3.up);
		public void LookAt(Vector3 worldPosition, Vector3 worldUp)
		{
			Vector3 f = worldPosition - position;
			if (f.sqrMagnitude > 1e-12f) rotation = Quaternion.LookRotation(f, worldUp);
		}

		// ------------------------------------------------------------------ Godot bridge
		internal static Godot.Vector3 ToGodot(Vector3 v) => new Godot.Vector3(-v.x, v.y, v.z);
		internal static Godot.Quaternion ToGodot(Quaternion q) => new Godot.Quaternion(q.x, -q.y, -q.z, q.w);
		internal static Vector3 FromGodot(Godot.Vector3 v) => new Vector3(-v.X, v.Y, v.Z);
		internal static Quaternion FromGodot(Godot.Quaternion q) => new Quaternion(q.X, -q.Y, -q.Z, q.W);

		/// Bind an existing Godot node (e.g. from an imported glb) WITHOUT changing either side; Unity TRS is read from it.
		internal void BindNode(Godot.Node3D node, bool readFromNode)
		{
			m_Node = node;
			if (readFromNode) { m_LocalPosition = FromGodot(node.Position); m_LocalRotation = FromGodot(node.Quaternion); m_LocalScale = new Vector3(node.Scale.X, node.Scale.Y, node.Scale.Z); Changed(); }
			else MarkGodotDirty();
		}
		internal void BindBone(Godot.Skeleton3D skel, int bone) { m_Skeleton = skel; m_Bone = bone; MarkGodotDirty(); }

		internal void MarkDirtyForGodot() => MarkGodotDirty();
		static readonly System.Collections.Generic.HashSet<string> s_BadRot = new();
		internal void PushToGodot()
		{
			if (!m_DirtyGodot) return;
			m_DirtyGodot = false;
			if (m_Node != null && Godot.GodotObject.IsInstanceValid(m_Node))
			{
				m_Node.Position = ToGodot(m_LocalPosition);
				var gq = ToGodot(m_LocalRotation);
				float l2 = gq.LengthSquared();
				if (!(l2 > 1e-12f) || float.IsInfinity(l2))
				{
					// zero/NaN quaternion (e.g. default(Quaternion) set by game code): Godot's Normalized() gives NaN and warns every
					// frame; keep the node unrotated and say once which object it is
					if (s_BadRot.Add(name)) Debug.LogWarning($"[transform] non-finite/zero rotation {m_LocalRotation} on '{name}' (drawn unrotated)");
					gq = Godot.Quaternion.Identity;
				}
				m_Node.Quaternion = gq.Normalized();
				m_Node.Scale = new Godot.Vector3(m_LocalScale.x, m_LocalScale.y, m_LocalScale.z);
			}
			else if (m_Skeleton != null && Godot.GodotObject.IsInstanceValid(m_Skeleton))
			{
				m_Skeleton.SetBonePosePosition(m_Bone, ToGodot(m_LocalPosition));
				m_Skeleton.SetBonePoseRotation(m_Bone, ToGodot(m_LocalRotation).Normalized());
				m_Skeleton.SetBonePoseScale(m_Bone, new Godot.Vector3(m_LocalScale.x, m_LocalScale.y, m_LocalScale.z));
			}
		}
		internal void SyncVisibility()
		{
			if (m_Node != null && Godot.GodotObject.IsInstanceValid(m_Node)) m_Node.Visible = gameObject.m_ActiveSelf;
		}

		// helpers used by Component.GetComponentsInChildren
		internal IEnumerable<Transform> SelfAndDescendants(bool includeInactive)
		{
			if (!includeInactive && !gameObject.activeInHierarchy) yield break;
			yield return this;
			foreach (var c in m_Children.ToArray())
				foreach (var d in c.SelfAndDescendants(includeInactive)) yield return d;
		}
		public new Component GetComponentInChildren(Type type) { foreach (var t in SelfAndDescendants(false)) { var c = t.gameObject.GetComponent(type); if (c != null) return c; } return null; }
		public new T GetComponentInChildren<T>() => (T)(object)GetComponentInChildren(typeof(T));
		public new Component[] GetComponentsInChildren(Type type, bool includeInactive = false) => SelfAndDescendants(includeInactive).SelectMany(t => t.gameObject.GetComponents(type)).ToArray();
		public new T[] GetComponentsInChildren<T>(bool includeInactive = false) => SelfAndDescendants(includeInactive).SelectMany(t => t.gameObject.GetComponents<T>()).ToArray();
		public new T GetComponentInParent<T>() { for (var t = this; t != null; t = t.m_Parent) { var c = t.gameObject.GetComponent<T>(); if (c != null) return c; } return default; }
	}
}
