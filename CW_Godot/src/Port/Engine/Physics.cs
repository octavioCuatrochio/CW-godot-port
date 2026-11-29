using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public struct LayerMask
	{
		int m_Mask;
		public int value { get => m_Mask; set => m_Mask = value; }
		public static implicit operator int(LayerMask mask) => mask.m_Mask;
		public static implicit operator LayerMask(int intVal) => new LayerMask { m_Mask = intVal };
		public static string LayerToName(int layer) => layer >= 0 && layer < 32 ? ProjectSettingsData.Layers[layer] : "";
		public static int NameToLayer(string layerName) { for (int i = 0; i < 32; i++) if (ProjectSettingsData.Layers[i] == layerName) return i; return -1; }
		public static int GetMask(params string[] layerNames) { int m = 0; foreach (var n in layerNames) { int l = NameToLayer(n); if (l >= 0) m |= 1 << l; } return m; }
	}

	public struct RaycastHit
	{
		internal Vector3 m_Point, m_Normal; internal float m_Distance; internal Collider m_Collider; internal Vector2 m_UV; internal int m_Triangle;
		public Vector3 point { get => m_Point; set => m_Point = value; }
		public Vector3 normal { get => m_Normal; set => m_Normal = value; }
		public float distance { get => m_Distance; set => m_Distance = value; }
		public Collider collider => m_Collider;
		public Rigidbody rigidbody => m_Collider != null ? m_Collider.attachedRigidbody : null;
		public Transform transform => rigidbody != null ? rigidbody.transform : m_Collider?.transform;
		public Vector2 textureCoord => m_UV;
		public Vector2 lightmapCoord => m_UV;
		public int triangleIndex => m_Triangle;
		public Vector3 barycentricCoordinate => Vector3.zero;
	}

	[Flags] public enum CollisionFlags { None = 0, Sides = 1, Above = 2, Below = 4, CollidedSides = 1, CollidedAbove = 2, CollidedBelow = 4 }
	public enum ForceMode { Force = 0, Acceleration = 5, Impulse = 1, VelocityChange = 2 }
	public enum RigidbodyInterpolation { None = 0, Interpolate = 1, Extrapolate = 2 }
	[Flags] public enum RigidbodyConstraints { None = 0, FreezePositionX = 2, FreezePositionY = 4, FreezePositionZ = 8, FreezeRotationX = 16, FreezeRotationY = 32, FreezeRotationZ = 64, FreezePosition = 14, FreezeRotation = 112, FreezeAll = 126 }
	public enum CollisionDetectionMode { Discrete = 0, Continuous = 1, ContinuousDynamic = 2 }

	public struct ContactPoint { public Vector3 point { get; internal set; } public Vector3 normal { get; internal set; } public Collider thisCollider { get; internal set; } public Collider otherCollider { get; internal set; } }
	public class Collision
	{
		public Vector3 relativeVelocity { get; internal set; }
		public Rigidbody rigidbody => collider?.attachedRigidbody;
		public Collider collider { get; internal set; }
		public Transform transform => collider?.transform;
		public GameObject gameObject => collider?.gameObject;
		public ContactPoint[] contacts { get; internal set; } = Array.Empty<ContactPoint>();
		public Vector3 impactForceSum => Vector3.zero;
	}
	public class ControllerColliderHit
	{
		public CharacterController controller { get; internal set; }
		public Collider collider { get; internal set; }
		public Rigidbody rigidbody => collider?.attachedRigidbody;
		public GameObject gameObject => collider?.gameObject;
		public Transform transform => collider?.transform;
		public Vector3 point { get; internal set; }
		public Vector3 normal { get; internal set; }
		public Vector3 moveDirection { get; internal set; }
		public float moveLength { get; internal set; }
	}

	public class Collider : Component
	{
		internal Godot.CollisionObject3D m_Body;     // StaticBody3D / Area3D / CharacterBody3D owning the shape
		internal Godot.CollisionShape3D m_Shape;
		bool m_Enabled = true; bool m_IsTrigger;
		public bool enabled { get => m_Enabled; set { m_Enabled = value; PhysicsBridge.Refresh(this); } }
		public bool isTrigger { get => m_IsTrigger; set { m_IsTrigger = value; PhysicsBridge.Refresh(this); } }
		internal void SetFlags(bool enabled, bool trigger) { m_Enabled = enabled; m_IsTrigger = trigger; }
		// Unity: one material slot. `material` returns this collider's own instance (made on first access from the shared one,
		// or from the default physic material when none is assigned) - it is never null; `sharedMaterial` the asset itself.
		PhysicMaterial m_Shared, m_Instance;
		public PhysicMaterial material
		{
			get => m_Instance ??= m_Shared != null
				? new PhysicMaterial(m_Shared.name + " (Instance)") { dynamicFriction = m_Shared.dynamicFriction, staticFriction = m_Shared.staticFriction, bounciness = m_Shared.bounciness }
				: new PhysicMaterial("Default (Instance)");
			set { m_Shared = value; m_Instance = value; }
		}
		public PhysicMaterial sharedMaterial { get => m_Instance ?? m_Shared; set { m_Shared = value; m_Instance = null; } }
		public Rigidbody attachedRigidbody => GetComponentInParent<Rigidbody>();
		public Bounds bounds => PhysicsBridge.Bounds(this);
		public bool Raycast(Ray ray, out RaycastHit hitInfo, float distance) => PhysicsBridge.RaycastCollider(this, ray, out hitInfo, distance);
		public Vector3 ClosestPointOnBounds(Vector3 position) => bounds.ClosestPoint(position);
		internal virtual void ShapeChanged() => PhysicsBridge.Refresh(this);
		internal override void OnActiveChanged(bool active) => PhysicsBridge.Refresh(this);
	}
	public class BoxCollider : Collider
	{
		Vector3 m_Center, m_Size = Vector3.one;
		public Vector3 center { get => m_Center; set { m_Center = value; ShapeChanged(); } }
		public Vector3 size { get => m_Size; set { m_Size = value; ShapeChanged(); } }
		public Vector3 extents { get => m_Size * 0.5f; set => size = value * 2f; }
	}
	public class SphereCollider : Collider
	{
		Vector3 m_Center; float m_Radius = 0.5f;
		public Vector3 center { get => m_Center; set { m_Center = value; ShapeChanged(); } }
		public float radius { get => m_Radius; set { m_Radius = value; ShapeChanged(); } }
	}
	public class CapsuleCollider : Collider
	{
		Vector3 m_Center; float m_Radius = 0.5f, m_Height = 2f; int m_Direction = 1;
		public Vector3 center { get => m_Center; set { m_Center = value; ShapeChanged(); } }
		public float radius { get => m_Radius; set { m_Radius = value; ShapeChanged(); } }
		public float height { get => m_Height; set { m_Height = value; ShapeChanged(); } }
		public int direction { get => m_Direction; set { m_Direction = value; ShapeChanged(); } }
	}
	public class MeshCollider : Collider
	{
		Mesh m_Mesh;
		public Mesh sharedMesh { get => m_Mesh; set { m_Mesh = value; ShapeChanged(); } }
		public bool convex { get; set; }
		public bool smoothSphereCollisions { get; set; }
	}
	public class WheelCollider : Collider { }

	/// Unity CharacterController (PhysX CCT semantics: collide-and-slide with step offset & slope limit).
	public class CharacterController : Collider
	{
		float m_Radius = 0.5f, m_Height = 2f; Vector3 m_Center;
		public float radius { get => m_Radius; set { m_Radius = value; ShapeChanged(); } }
		public float height { get => m_Height; set { m_Height = value; ShapeChanged(); } }
		public Vector3 center { get => m_Center; set { m_Center = value; ShapeChanged(); } }
		public float slopeLimit { get; set; } = 45f;
		public float stepOffset { get; set; } = 0.3f;
		public float skinWidth { get; set; } = 0.08f;
		public float minMoveDistance { get; set; }
		public bool detectCollisions { get; set; } = true;
		public bool isGrounded => (collisionFlags & CollisionFlags.Below) != 0;
		public Vector3 velocity { get; internal set; }
		public CollisionFlags collisionFlags { get; internal set; }
		public CollisionFlags Move(Vector3 motion) => PhysicsBridge.MoveController(this, motion);
		public bool SimpleMove(Vector3 speed)
		{
			Vector3 m = speed * CW.Port.GameTime.deltaTime; m.y += Physics.gravity.y * CW.Port.GameTime.deltaTime;
			Move(m); return isGrounded;
		}
	}

	public class Rigidbody : Component
	{
		internal Godot.RigidBody3D m_Godot;
		// Unity Rigidbody on the shim's physics: a Godot RigidBody3D owns the GameObject's collider shapes. Setters push to it,
		// the frame loop reads the simulated transform back into the Unity transform (PhysicsBridge.SyncRigidbodies).
		public Vector3 velocity { get => PhysicsBridge.GetVelocity(this); set => PhysicsBridge.SetVelocity(this, value); }
		public Vector3 angularVelocity { get => PhysicsBridge.GetAngularVelocity(this); set => PhysicsBridge.SetAngularVelocity(this, value); }
		float m_Drag, m_AngularDrag = 0.05f, m_Mass = 1f;
		public float drag { get => m_Drag; set { m_Drag = value; PhysicsBridge.ApplyRigidbody(this); } }
		public float angularDrag { get => m_AngularDrag; set { m_AngularDrag = value; PhysicsBridge.ApplyRigidbody(this); } }
		public float mass { get => m_Mass; set { m_Mass = value; PhysicsBridge.ApplyRigidbody(this); } }
		bool m_UseGravity = true;
		public bool useGravity { get => m_UseGravity; set { m_UseGravity = value; PhysicsBridge.ApplyRigidbody(this); } }
		bool m_Kinematic;
		public bool isKinematic { get => m_Kinematic; set { m_Kinematic = value; PhysicsBridge.ApplyRigidbody(this); } }
		public bool freezeRotation { get; set; }
		RigidbodyConstraints m_Constraints;
		public RigidbodyConstraints constraints { get => m_Constraints; set { m_Constraints = value; PhysicsBridge.ApplyRigidbody(this); } }
		CollisionDetectionMode m_Ccd;
		public CollisionDetectionMode collisionDetectionMode { get => m_Ccd; set { m_Ccd = value; PhysicsBridge.ApplyRigidbody(this); } }
		Vector3 m_CenterOfMass;
		public Vector3 centerOfMass { get => m_CenterOfMass; set { m_CenterOfMass = value; PhysicsBridge.ApplyRigidbody(this); } }
		public Vector3 worldCenterOfMass => m_Godot != null && Godot.GodotObject.IsInstanceValid(m_Godot) ? Transform.FromGodot(m_Godot.GlobalTransform * Transform.ToGodot(m_CenterOfMass)) : transform.TransformPoint(m_CenterOfMass);
		public Vector3 position { get => transform.position; set { transform.position = value; PhysicsBridge.Teleport(this); } }
		public Quaternion rotation { get => transform.rotation; set { transform.rotation = value; PhysicsBridge.Teleport(this); } }
		public RigidbodyInterpolation interpolation { get; set; }
		public int solverIterationCount { get; set; } = 7;
		public float sleepVelocity { get; set; } = 0.14f;
		public float sleepAngularVelocity { get; set; } = 0.14f;
		public float maxAngularVelocity { get; set; } = 7f;
		public bool detectCollisions { get; set; } = true;
		public void AddForce(Vector3 force, ForceMode mode = ForceMode.Force) => PhysicsBridge.AddForce(this, force, mode);
		public void AddForce(float x, float y, float z, ForceMode mode = ForceMode.Force) => AddForce(new Vector3(x, y, z), mode);
		public void AddRelativeForce(Vector3 force, ForceMode mode = ForceMode.Force) => AddForce(transform.TransformDirection(force), mode);
		public void AddTorque(Vector3 torque, ForceMode mode = ForceMode.Force) => PhysicsBridge.AddTorque(this, torque, mode);
		public void AddRelativeTorque(Vector3 torque, ForceMode mode = ForceMode.Force) => AddTorque(transform.TransformDirection(torque), mode);
		public void AddForceAtPosition(Vector3 force, Vector3 position, ForceMode mode = ForceMode.Force) => PhysicsBridge.AddForceAt(this, force, position, mode);
		public void AddExplosionForce(float explosionForce, Vector3 explosionPosition, float explosionRadius, float upwardsModifier = 0f, ForceMode mode = ForceMode.Force)
		{
			Vector3 d = worldCenterOfMass - explosionPosition; float dist = d.magnitude; if (dist > explosionRadius && explosionRadius > 0) return;
			float f = explosionRadius > 0 ? explosionForce * (1f - dist / explosionRadius) : explosionForce;
			Vector3 dir = d.normalized; dir.y += upwardsModifier; AddForce(dir.normalized * f, mode);
		}
		public void MovePosition(Vector3 position) { transform.position = position; PhysicsBridge.Teleport(this); }
		public void MoveRotation(Quaternion rot) { transform.rotation = rot; PhysicsBridge.Teleport(this); }
		public void Sleep() { PhysicsBridge.Sleep(this, true); }
		public void WakeUp() { PhysicsBridge.Sleep(this, false); }
		public bool IsSleeping() => PhysicsBridge.IsSleeping(this);
		public Vector3 GetPointVelocity(Vector3 worldPoint) => velocity + Vector3.CrossRaw(-angularVelocity, worldPoint - worldCenterOfMass);   // geometric (Godot) angular velocity = -angularVelocity
	}
	public class Joint : Component
	{
		public Rigidbody connectedBody { get; set; }
		public Vector3 anchor { get; set; }
		public Vector3 axis { get; set; } = Vector3.forward;
		public bool enableCollision { get; set; }
		public float breakForce { get; set; } = float.PositiveInfinity;
		public float breakTorque { get; set; } = float.PositiveInfinity;
		internal Godot.Joint3D m_Joint;   // PhysicsBridge.JointBridge
	}
	/// Unity CharacterJoint: swing (two orthogonal half-angles) + twist (low..high) about `axis`. Godot's ConeTwistJoint3D has a
	/// single cone and one twist span, so the two swing limits collapse to a cone of the tighter one and the twist range to its
	/// full width (documented approximation).
	public class CharacterJoint : Joint
	{
		public Vector3 swingAxis { get; set; } = Vector3.up;
		public float lowTwistLimit { get; set; } = -80f;
		public float highTwistLimit { get; set; }
		public float swing1Limit { get; set; } = 10f;
		public float swing2Limit { get; set; } = 10f;
	}
	public class HingeJoint : Joint { public float angle { get; set; } public bool useLimits { get; set; } public float minLimit { get; set; } public float maxLimit { get; set; } public bool useMotor { get; set; } public float motorTargetVelocity { get; set; } public float motorForce { get; set; } }
	public class FixedJoint : Joint { }
	public class SpringJoint : Joint { public float spring { get; set; } = 10f; public float damper { get; set; } = 0.2f; public float minDistance { get; set; } public float maxDistance { get; set; } }
	public class ConstantForce : Behaviour { public Vector3 force { get; set; } public Vector3 relativeForce { get; set; } public Vector3 torque { get; set; } }

	public static class Physics
	{
		public const int kIgnoreRaycastLayer = 1 << 2;
		public const int kDefaultRaycastLayers = ~kIgnoreRaycastLayer;
		public const int kAllLayers = ~0;
		public const int IgnoreRaycastLayer = kIgnoreRaycastLayer;
		public const int DefaultRaycastLayers = kDefaultRaycastLayers;
		public const int AllLayers = kAllLayers;
		public static Vector3 gravity { get; set; } = new Vector3(0, -9.81f, 0);
		public static float minPenetrationForPenalty { get; set; } = 0.01f;
		public static float bounceThreshold { get; set; } = 2f;
		public static float sleepVelocity { get; set; } = 0.15f;
		public static float sleepAngularVelocity { get; set; } = 0.14f;
		public static float maxAngularVelocity { get; set; } = 7f;
		public static int solverIterationCount { get; set; } = 7;
		public static bool raycastsHitTriggers { get; set; } = true;

		public static bool Raycast(Vector3 origin, Vector3 direction, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.Raycast(origin, direction, out _, distance, layerMask);
		public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.Raycast(origin, direction, out hitInfo, distance, layerMask);
		public static bool Raycast(Ray ray, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.Raycast(ray.origin, ray.direction, out _, distance, layerMask);
		public static bool Raycast(Ray ray, out RaycastHit hitInfo, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.Raycast(ray.origin, ray.direction, out hitInfo, distance, layerMask);
		public static RaycastHit[] RaycastAll(Ray ray, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.RaycastAll(ray.origin, ray.direction, distance, layerMask);
		public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.RaycastAll(origin, direction, distance, layerMask);
		public static bool Linecast(Vector3 start, Vector3 end, int layerMask = DefaultRaycastLayers) => Linecast(start, end, out _, layerMask);
		public static bool Linecast(Vector3 start, Vector3 end, out RaycastHit hitInfo, int layerMask = DefaultRaycastLayers) { Vector3 d = end - start; return PhysicsBridge.Raycast(start, d, out hitInfo, d.magnitude, layerMask); }
		public static Collider[] OverlapSphere(Vector3 position, float radius, int layerMask = AllLayers) => PhysicsBridge.OverlapSphere(position, radius, layerMask);
		public static bool CheckSphere(Vector3 position, float radius, int layerMask = DefaultRaycastLayers) => OverlapSphere(position, radius, layerMask).Length > 0;
		public static bool CheckCapsule(Vector3 start, Vector3 end, float radius, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(start, end, radius, Vector3.up, out _, 0f, layerMask, overlapOnly: true);
		public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(origin, origin, radius, direction, out hitInfo, distance, layerMask);
		public static bool SphereCast(Ray ray, float radius, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(ray.origin, ray.origin, radius, ray.direction, out _, distance, layerMask);
		public static bool SphereCast(Ray ray, float radius, out RaycastHit hitInfo, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(ray.origin, ray.origin, radius, ray.direction, out hitInfo, distance, layerMask);
		public static RaycastHit[] SphereCastAll(Ray ray, float radius, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(ray.origin, ray.origin, radius, ray.direction, out var h, distance, layerMask) ? new[] { h } : Array.Empty<RaycastHit>();
		public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction, out RaycastHit hitInfo, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(point1, point2, radius, direction, out hitInfo, distance, layerMask);
		public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction, float distance = Mathf.Infinity, int layerMask = DefaultRaycastLayers) => PhysicsBridge.CapsuleCast(point1, point2, radius, direction, out _, distance, layerMask);
		public static void IgnoreCollision(Collider collider1, Collider collider2, bool ignore = true) => PhysicsBridge.IgnoreCollision(collider1, collider2, ignore);
		public static void IgnoreLayerCollision(int layer1, int layer2, bool ignore = true) => PhysicsBridge.IgnoreLayerCollision(layer1, layer2, ignore);
		public static bool GetIgnoreLayerCollision(int layer1, int layer2) => PhysicsBridge.GetIgnoreLayerCollision(layer1, layer2);
	}
}
