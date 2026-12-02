using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public enum Space { World = 0, Self = 1 }

	/// Unity Transform in GODOT space (REWRITE 4.1b/3.6): local position/rotation/scale are Godot values, the hierarchy's
	/// world transforms are Godot Transform3D products, and the bound Godot node (Node3D, or a Skeleton3D bone) gets them
	/// as they are. The game code runs in Godot space too (4.1b-2), so the API returns the same numbers.
	public class Transform : Component, IEnumerable
	{
		internal Godot.Vector3 g_LocalPosition = Godot.Vector3.Zero;
		internal Godot.Quaternion g_LocalRotation = Godot.Quaternion.Identity;
		internal Godot.Vector3 g_LocalScale = Godot.Vector3.One;
		/// Unity-space views of the local TRS (game-facing conversions)
		internal Vector3 m_LocalPosition { get => FromGodot(g_LocalPosition); set { g_LocalPosition = ToGodot(value); Changed(); } }
		internal Quaternion m_LocalRotation { get => FromGodot(g_LocalRotation); set { g_LocalRotation = ToGodot(value); Changed(); } }
		internal Vector3 m_LocalScale { get => new Vector3(g_LocalScale.X, g_LocalScale.Y, g_LocalScale.Z); set { g_LocalScale = new Godot.Vector3(value.x, value.y, value.z); Changed(); } }
		Transform m_ParentF;
		internal Transform m_Parent { get => m_ParentF; set { if ((object)m_ParentF != value) { m_ParentF = value; GameObject.s_HierStamp++; } } }
		internal readonly List<Transform> m_Children = new();
		// Godot binding (REWRITE 3.6a/b): every Transform owns a Node3D from creation (a placeholder until a glb node is bound);
		// the node tree is the Unity hierarchy and every pose change is written to the node at once (the fields are its read cache)
		internal Godot.Node3D m_Node = new Godot.Node3D { RotationEditMode = Godot.Node3D.RotationEditModeEnum.Quaternion };
		/// node -> Transform (REWRITE 3.6d: messages walk the node tree)
		internal static readonly Dictionary<Godot.Node, Transform> s_ByNode = new();
		internal static Transform OfNode(Godot.Node n) => n != null && s_ByNode.TryGetValue(n, out var t) ? t : null;
		internal void RegisterNode() => s_ByNode[m_Node] = this;
		internal void UnregisterNode() { if (m_Node != null && OfNode(m_Node) == this) s_ByNode.Remove(m_Node); }
		internal bool m_NodePlaceholder = true;
		internal Godot.Skeleton3D m_Skeleton; internal int m_Bone = -1;
		internal int m_AnimDriven;   // REWRITE.md "Animation rig": the AnimationBatch batch whose deferred pose drives this Transform
		internal static int s_HierVer;   // bumped on every reparent (AnimationRig's cached mixing-transform answers)
		bool m_BoneDirty;   // bone Transforms: pose not yet copied to the Skeleton3D (FlushBonePoses)
		// world cache (perf): valid while this Transform's local pose and its parent's world result are the ones it was built
		// from; stamps are unique, so a parent's new world stamp invalidates the whole subtree lazily (no global invalidation)
		static long s_Stamp;
		long m_LocalVer = ++s_Stamp, m_WorldVer, m_CacheLocalVer = -1, m_CacheParentVer = -1; Transform m_CacheParent;
		Godot.Transform3D m_CacheWorld; Godot.Quaternion m_CacheRot;

		void Changed() { m_LocalVer = ++s_Stamp; WriteNode(); MarkBoneDirty(); MarkMoved(); }
		/// perf: world pose changed since the last physics sync (PhysicsBridge.SyncAll bumps s_MovedEpoch). Marked on this
		/// Transform and its descendants at most once per epoch (a subtree already marked this epoch is skipped).
		internal static int s_MovedEpoch = 1;
		internal int m_MovedEpoch;
		void MarkMoved()
		{
			if (m_MovedEpoch == s_MovedEpoch) return;
			m_MovedEpoch = s_MovedEpoch;
			for (int i = 0; i < m_Children.Count; i++) m_Children[i].MarkMoved();
		}
		static readonly System.Collections.Generic.HashSet<string> s_BadRot = new();
		/// the pose goes to the node immediately (Godot draws/attaches from it; no end-of-frame sync)
		void WriteNode()
		{
			if (m_Node == null || !Godot.GodotObject.IsInstanceValid(m_Node)) return;
			var gq = g_LocalRotation; float l2 = gq.LengthSquared();
			if (!(l2 > 1e-12f) || float.IsInfinity(l2))
			{
				// zero/NaN quaternion (e.g. default(Quaternion) set by game code): keep the node unrotated and say once which object it is
				if (s_BadRot.Add(name)) Log.Warning($"[transform] non-finite/zero rotation {m_LocalRotation} on '{name}' (drawn unrotated)");
				gq = Godot.Quaternion.Identity;
			}
			gq = gq.Normalized();
			// REWRITE.md: only the components that differ from this Transform's last write to this node. Nothing else writes
			// the node's pose, and each Node3D setter changes only its own part (origin, quaternion, scale), so the node ends
			// in the same state; each skipped setter is one engine call and transform propagation fewer. The first write after
			// a (re)bind sets all three (an imported node's own transform is replaced, as before).
			bool all = !m_NodeWritten;
			if (all || !Same(g_LocalPosition, m_NodePos)) m_Node.Position = g_LocalPosition;
			if (all || !Same(gq, m_NodeRot)) m_Node.Quaternion = gq;
			if (all || !Same(g_LocalScale, m_NodeScl)) m_Node.Scale = g_LocalScale;
			m_NodePos = g_LocalPosition; m_NodeRot = gq; m_NodeScl = g_LocalScale; m_NodeWritten = true;
		}
		Godot.Vector3 m_NodePos, m_NodeScl; Godot.Quaternion m_NodeRot; bool m_NodeWritten;
		/// engine-side writers that move the node itself (physics write-back, animation players) refresh the cache from it
		/// a bone Transform's pose goes to its Skeleton3D bone at the end of the frame (the skeleton draws from its own bone array)
		// HOTSPOTS S05: a dedicated server draws no skeleton (only dev dumps and the launcher read Skeleton3D poses)
		internal void MarkBoneDirty() { if (m_Skeleton == null || m_BoneDirty || s_NoVisuals) return; m_BoneDirty = true; UnityRuntime.MarkBoneDirty(this); }
		static bool s_NoVisuals => CW.CWBoot.Dedicated;

		public Vector3 localPosition { get => m_LocalPosition; set { g_LocalPosition = ToGodot(value); Changed(); } }
		public Quaternion localRotation { get => m_LocalRotation; set { g_LocalRotation = Unit(ToGodot(value)); Changed(); } }
		public Vector3 localScale { get => m_LocalScale; set { g_LocalScale = new Godot.Vector3(value.x, value.y, value.z); Changed(); } }
		public Vector3 localEulerAngles { get => m_LocalRotation.eulerAngles; set { m_LocalRotation = Quaternion.Euler(value); Changed(); } }

		void UpdateCache()
		{
			long pv = 0;
			if (m_Parent != null) { m_Parent.UpdateCache(); pv = m_Parent.m_WorldVer; }
			if (m_CacheLocalVer == m_LocalVer && m_CacheParentVer == pv && m_CacheParent == m_Parent) return;
			var local = new Godot.Transform3D(new Godot.Basis(g_LocalRotation.Normalized()) * Godot.Basis.FromScale(g_LocalScale), g_LocalPosition);   // T * R * S
			if (m_Parent != null) { m_CacheWorld = m_Parent.m_CacheWorld * local; m_CacheRot = Unit(m_Parent.m_CacheRot * g_LocalRotation); }
			else { m_CacheWorld = local; m_CacheRot = Unit(g_LocalRotation); }
			m_CacheLocalVer = m_LocalVer; m_CacheParentVer = pv; m_CacheParent = m_Parent; m_WorldVer = ++s_Stamp;
		}
		/// world transform in Godot space (engine side: bridges, nodes)
		internal Godot.Transform3D GodotWorld { get { UpdateCache(); return m_CacheWorld; } }
		internal Godot.Vector3 GodotPosition { get { UpdateCache(); return m_CacheWorld.Origin; } }
		internal Godot.Quaternion GodotRotation { get { UpdateCache(); return m_CacheRot; } }
		/// changes whenever the world pose changes (PhysX geometry cache key)
		internal long WorldVersion { get { UpdateCache(); return m_WorldVer; } }
		/// world position / rotation set in Godot space (engine side: physics write-back)
		internal void SetGodotPosition(Godot.Vector3 g) { if (m_Parent != null) { m_Parent.UpdateCache(); g = m_Parent.m_CacheWorld.AffineInverse() * g; } g_LocalPosition = g; Changed(); }
		internal void SetGodotRotation(Godot.Quaternion g) { g = Unit(g); if (m_Parent != null) { m_Parent.UpdateCache(); g = m_Parent.m_CacheRot.Inverse() * g; } g_LocalRotation = Unit(g); Changed(); }
		/// the matrix of a Godot-space transform (the game runs in Godot space, REWRITE 4.1b-2: no mirror conjugation)
		static Matrix4x4 UnityMatrix(in Godot.Transform3D t)
		{
			var b = t.Basis; var o = t.Origin;
			return new Matrix4x4
			{
				m00 = b.X.X, m10 = b.X.Y, m20 = b.X.Z, m30 = 0f,
				m01 = b.Y.X, m11 = b.Y.Y, m21 = b.Y.Z, m31 = 0f,
				m02 = b.Z.X, m12 = b.Z.Y, m22 = b.Z.Z, m32 = 0f,
				m03 = o.X, m13 = o.Y, m23 = o.Z, m33 = 1f,
			};
		}
		public Matrix4x4 localToWorldMatrix { get { UpdateCache(); return UnityMatrix(m_CacheWorld); } }
		public Matrix4x4 worldToLocalMatrix { get { UpdateCache(); return UnityMatrix(m_CacheWorld.AffineInverse()); } }
		public Vector3 position
		{
			get { UpdateCache(); return FromGodot(m_CacheWorld.Origin); }
			set { var g = ToGodot(value); if (m_Parent != null) { m_Parent.UpdateCache(); g = m_Parent.m_CacheWorld.AffineInverse() * g; } g_LocalPosition = g; Changed(); }
		}
		/// Unity's Transform keeps rotations unit length (it normalizes what it is given); Godot's quaternion ops throw on
		/// non-unit input, so products and assigned values are normalized here (zero or non-finite -> identity)
		static Godot.Quaternion Unit(Godot.Quaternion q) { float l = q.LengthSquared(); return float.IsFinite(l) && l > 1e-12f ? (Math.Abs(l - 1f) <= 1e-6f ? q : q.Normalized())   /* Godot C# IsNormalized: |len²-1| <= Mathf.Epsilon (1e-6) */ : Godot.Quaternion.Identity; }
		/// the Transform's rotation normalisation (Unity keeps rotations unit length), for writers outside this class
		internal static Godot.Quaternion UnitRotation(Godot.Quaternion q) => Unit(q);
		internal static Quaternion UnitRotationU(Quaternion q) => FromGodot(Unit(ToGodot(q)));
		/// engine-side local pose write in Godot types (animation blend): the given channels, one change
		internal void SetGodotLocal(Godot.Vector3? pos, Godot.Quaternion? rot, Godot.Vector3? scl)
		{
			// REWRITE.md: a write that changes no bit is skipped (the node, bone and physics sync would get the same values;
			// held and clamped animation poses rewrite the same pose every frame)
			Godot.Quaternion ur = rot is { } r0 ? Unit(r0) : default;
			if ((pos is not { } p0 || Same(p0, g_LocalPosition)) && (rot == null || Same(ur, g_LocalRotation)) && (scl is not { } s0 || Same(s0, g_LocalScale))) { SkippedWrites++; return; }
			if (pos is { } p) g_LocalPosition = p;
			if (rot != null) g_LocalRotation = ur;
			if (scl is { } s) g_LocalScale = s;
			// HOTSPOTS S05: on a dedicated server an animation pose stays in the C# Transform (what physics, hit boxes and game
			// code read; collider bodies are top-level nodes placed from it): no node write. A later ordinary write sends
			// the node whatever differs from its last written pose.
			if (s_NoVisuals) { m_LocalVer = ++s_Stamp; MarkMoved(); return; }
			Changed();
		}
		internal static long SkippedWrites;   // stats (--cw-debug)
		static bool Same(Godot.Vector3 a, Godot.Vector3 b) => BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) && BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) && BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);
		static bool Same(Godot.Quaternion a, Godot.Quaternion b) => BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) && BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) && BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z) && BitConverter.SingleToInt32Bits(a.W) == BitConverter.SingleToInt32Bits(b.W);
		public Quaternion rotation
		{
			get { UpdateCache(); return FromGodot(m_CacheRot); }
			set { var g = Unit(ToGodot(value)); if (m_Parent != null) { m_Parent.UpdateCache(); g = m_Parent.m_CacheRot.Inverse() * g; } g_LocalRotation = Unit(g); Changed(); }
		}
		public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); }
		public Vector3 lossyScale
		{
			// Unity Transform::GetWorldScaleLossy: the diagonal of inverse(world rotation) * world rotation-and-scale
			// (parentRS * R * S). With rotated children of non-uniformly scaled parents this is not the product of the
			// local scales (bay5's fence boxes: the product made them 0.145 thick instead of 0.099, and the server's
			// PhysX boxes are built from this value). The x mirror between the spaces leaves the diagonal unchanged.
			get
			{
				UpdateCache();
				var m = new Godot.Basis(m_CacheRot).Transposed() * m_CacheWorld.Basis;
				return new Vector3(m.Row0.X, m.Row1.Y, m.Row2.Z);
			}
		}
		/// Unity's right (+x in Unity) is -x in Godot space (REWRITE 4.1b-2)
		public Vector3 right { get => rotation * new Vector3(-1f, 0f, 0f); set => rotation = Quaternion.FromToRotation(new Vector3(-1f, 0f, 0f), value); }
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
			m_Parent = p; s_HierVer++;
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
		/// the node's sibling order follows the Unity order (message traversal walks the nodes)
		/// after binding a node tree (glb scene/prefab clone): child Transforms' nodes in Unity's child order, behind the
		/// node's own non-Transform children (meshes, skeletons, hosts)
		internal void SortChildNodes()
		{
			if (m_Node == null || !Godot.GodotObject.IsInstanceValid(m_Node)) return;
			foreach (var c in m_Children)
			{
				if (c.m_Node != null && c.m_Node.GetParent() == m_Node) m_Node.MoveChild(c.m_Node, -1);
				c.SortChildNodes();
			}
		}
		void MoveNodeInParent(bool first) { var p = m_Node?.GetParent(); if (p != null) p.MoveChild(m_Node, first ? 0 : -1); }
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

		public Vector3 TransformPoint(Vector3 p) => FromGodot(GodotWorld * ToGodot(p));
		public Vector3 TransformPoint(float x, float y, float z) => TransformPoint(new Vector3(x, y, z));
		public Vector3 InverseTransformPoint(Vector3 p) => FromGodot(GodotWorld.AffineInverse() * ToGodot(p));
		public Vector3 InverseTransformPoint(float x, float y, float z) => InverseTransformPoint(new Vector3(x, y, z));
		public Vector3 TransformDirection(Vector3 d) => FromGodot(GodotRotation.Normalized() * ToGodot(d));
		public Vector3 TransformDirection(float x, float y, float z) => TransformDirection(new Vector3(x, y, z));
		public Vector3 InverseTransformDirection(Vector3 d) => FromGodot(GodotRotation.Normalized().Inverse() * ToGodot(d));
		public Vector3 InverseTransformDirection(float x, float y, float z) => InverseTransformDirection(new Vector3(x, y, z));
		public Vector3 TransformVector(Vector3 v) => FromGodot(GodotWorld.Basis * ToGodot(v));
		public Vector3 InverseTransformVector(Vector3 v) => FromGodot(GodotWorld.AffineInverse().Basis * ToGodot(v));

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
		/// the game runs in Godot space (REWRITE 4.1b-2): game values and Godot values are the same numbers; these are
		/// plain type copies. Unity data and shader inputs cross the mirror in CW.Port.UnitySpace.
		internal static Godot.Vector3 ToGodot(Vector3 v) => new Godot.Vector3(v.x, v.y, v.z);
		internal static Godot.Quaternion ToGodot(Quaternion q) => new Godot.Quaternion(q.x, q.y, q.z, q.w);
		internal static Vector3 FromGodot(Godot.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
		internal static Quaternion FromGodot(Godot.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);

		/// Bind an existing Godot node (e.g. from an imported glb) in place of this Transform's node: what hangs under the old
		/// node (child Transforms' nodes, audio players, particles...) moves under the new one and the placeholder is freed.
		/// readFromNode: the node's pose becomes the Transform's; otherwise the Transform's pose is written to the node.
		internal void BindNode(Godot.Node3D node, bool readFromNode)
		{
			var old = m_Node;
			if (old != node && old != null && Godot.GodotObject.IsInstanceValid(old))
			{
				foreach (var ch in old.GetChildren()) ch.Reparent(node, false);
				if (m_NodePlaceholder) { old.GetParent()?.RemoveChild(old); old.QueueFree(); }
			}
			UnregisterNode();
			m_Node = node; m_NodePlaceholder = false; m_NodeWritten = false; RegisterNode();
			node.RotationEditMode = Godot.Node3D.RotationEditModeEnum.Quaternion;
			if (readFromNode) { g_LocalPosition = node.Position; g_LocalRotation = node.Quaternion; g_LocalScale = node.Scale; Changed(); }
			else WriteNode();
		}
		internal void BindBone(Godot.Skeleton3D skel, int bone) { m_Skeleton = skel; m_Bone = bone; MarkBoneDirty(); }

		/// end of frame (UnityRuntime.FlushBonePoses): this bone's pose to its Skeleton3D
		internal void PushBonePose()
		{
			if (!m_BoneDirty) return;
			m_BoneDirty = false;
			if (m_Skeleton != null && Godot.GodotObject.IsInstanceValid(m_Skeleton))
			{
				m_Skeleton.SetBonePosePosition(m_Bone, g_LocalPosition);
				m_Skeleton.SetBonePoseRotation(m_Bone, g_LocalRotation.Normalized());
				m_Skeleton.SetBonePoseScale(m_Bone, g_LocalScale);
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
