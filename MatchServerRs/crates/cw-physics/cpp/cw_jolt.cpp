// MatchServerRs cw-physics: the part of Godot 4.7.2-stable's modules/jolt_physics that answers the game's queries, on a
// small world of our own (no Godot object model). Ported function by function from
//   modules/jolt_physics/spaces/jolt_physics_direct_space_state_3d.cpp  (intersect_ray, intersect_shape, cast_motion,
//        collide_shape, rest_info, _cast_motion_impl, _generate_manifold, _collide_shape_queries)
//   modules/jolt_physics/spaces/jolt_query_filter_3d.cpp, jolt_space_3d.cpp (PhysicsSystem set-up, step),
//   modules/jolt_physics/shapes/jolt_{box,capsule,sphere,concave_polygon,convex_polygon,height_map}_shape_3d.cpp (_build),
//   modules/jolt_physics/shapes/jolt_shape_3d.cpp (with_user_data, with_basis_origin, with_double_sided),
//   modules/jolt_physics/objects/jolt_{body,area,shaped_object}_3d.cpp (body creation settings, kinematic move),
//   modules/jolt_physics/jolt_project_settings.cpp (the default values: project.godot sets no jolt_physics_3d setting).
// Godot (MIT): Copyright (c) 2014-present Godot Engine contributors; (c) 2007-2014 Juan Linietsky, Ariel Manzur.
// Jolt (MIT): Copyright 2021 Jorrit Rouwe.
#include "cw_jolt.h"

#include "cw_godot_compat.h"

#include <Jolt/Jolt.h>

#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemSingleThreaded.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Geometry/ConvexSupport.h>
#include <Jolt/Physics/Body/Body.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Body/BodyFilter.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseQuery.h>
#include <Jolt/Physics/Collision/CastResult.h>
#include <Jolt/Physics/Collision/CollideShape.h>
#include <Jolt/Physics/Collision/CollisionCollectorImpl.h>
#include <Jolt/Physics/Collision/InternalEdgeRemovingCollector.h>
#include <Jolt/Physics/Collision/ManifoldBetweenTwoFaces.h>
#include <Jolt/Physics/Collision/NarrowPhaseQuery.h>
#include <Jolt/Physics/Collision/RayCast.h>
#include <Jolt/Physics/Collision/Shape/BoxShape.h>
#include <Jolt/Physics/Collision/Shape/CapsuleShape.h>
#include <Jolt/Physics/Collision/Shape/ConvexHullShape.h>
#include <Jolt/Physics/Collision/Shape/EmptyShape.h>
#include <Jolt/Physics/Collision/Shape/HeightFieldShape.h>
#include <Jolt/Physics/Collision/Shape/MeshShape.h>
#include <Jolt/Physics/Collision/Shape/OffsetCenterOfMassShape.h>
#include <Jolt/Physics/Collision/Shape/RotatedTranslatedShape.h>
#include <Jolt/Physics/Collision/Shape/ScaledShape.h>
#include <Jolt/Physics/Collision/Shape/SphereShape.h>
#include <Jolt/Physics/PhysicsSettings.h>
#include <Jolt/Physics/PhysicsSystem.h>
#include <Jolt/RegisterTypes.h>

#include "godot_jolt/misc/jolt_math_funcs.h"
#include "godot_jolt/shapes/jolt_custom_double_sided_shape.h"
#include "godot_jolt/shapes/jolt_custom_motion_shape.h"
#include "godot_jolt/shapes/jolt_custom_user_data_shape.h"
#include "godot_jolt/spaces/jolt_broad_phase_layer.h"
#include "godot_jolt/spaces/jolt_layers.h"
#include "godot_jolt/spaces/jolt_query_collectors.h"

#include <mutex>

// ---------------------------------------------------------------------------------------------------------------------
// misc/jolt_type_conversions.h (the used subset, same bodies)
static inline Vector3 to_godot(const JPH::Vec3 &v) { return Vector3((real_t)v.GetX(), (real_t)v.GetY(), (real_t)v.GetZ()); }
static inline Basis to_godot(const JPH::Quat &q) { return Basis(Quaternion(q.GetX(), q.GetY(), q.GetZ(), q.GetW())); }
static inline JPH::Vec3 to_jolt(const Vector3 &v) { return JPH::Vec3((float)v.x, (float)v.y, (float)v.z); }
static inline JPH::Quat to_jolt(const Basis &b) {
	const Quaternion quat = b.get_quaternion().normalized();
	return JPH::Quat((float)quat.x, (float)quat.y, (float)quat.z, (float)quat.w);
}
static inline JPH::RVec3 to_jolt_r(const Vector3 &v) { return JPH::RVec3(v.x, v.y, v.z); }
static inline JPH::RMat44 to_jolt_r(const Transform3D &t) {
	const Basis &b = t.basis;
	const Vector3 &o = t.origin;
	return JPH::RMat44(JPH::Vec4(b[0][0], b[1][0], b[2][0], 0.0f), JPH::Vec4(b[0][1], b[1][1], b[2][1], 0.0f),
			JPH::Vec4(b[0][2], b[1][2], b[2][2], 0.0f), JPH::RVec3(o.x, o.y, o.z));
}

// Needed by jolt_query_collectors.h's JoltQueryCollectorMotion (a template we never instantiate).
// ---------------------------------------------------------------------------------------------------------------------
// jolt_project_settings.cpp defaults (4.7.2). CW_Godot/project.godot has no physics/jolt_physics_3d/* entry.
namespace JoltProjectSettings {
constexpr int simulation_velocity_steps = 10;
constexpr int simulation_position_steps = 2;
constexpr bool use_enhanced_internal_edge_removal_for_bodies = true;
constexpr float penetration_slop = 0.02f;
constexpr float speculative_contact_distance = 0.02f;
constexpr float baumgarte_stabilization_factor = 0.2f;
constexpr float bounce_velocity_threshold = 1.0f;
constexpr bool sleep_allowed = true;
constexpr float sleep_velocity_threshold = 0.03f;
constexpr float sleep_time_threshold = 0.5f;
constexpr float ccd_movement_threshold = 0.75f;
constexpr float ccd_max_penetration = 0.25f;
constexpr bool body_pair_contact_cache_enabled = true;
constexpr bool use_enhanced_internal_edge_removal_for_queries = false;
constexpr bool enable_ray_cast_face_index = false;
constexpr bool use_enhanced_internal_edge_removal_for_motion_queries = true;
constexpr float collision_margin_fraction = 0.08f;
constexpr float max_linear_velocity = 500.0f;
constexpr int max_bodies = 10240;
constexpr int max_body_pairs = 65536;
constexpr int max_contact_constraints = 20480;
} // namespace JoltProjectSettings

// Math::deg_to_rad(2.0f) / (50.0f) and the derived values (read_settings): computed as Godot does, on floats.
static float g_body_pair_cache_distance_sq() { float d = 0.001f; return d * d; }
static float g_body_pair_cache_angle_cos_div2() { float a = 2.0f * (float)(3.14159265358979323846 / 180.0); return Math::cos(a / 2.0f); }
static float g_active_edge_threshold_cos() { float a = 50.0f * (float)(3.14159265358979323846 / 180.0); return Math::cos(a); }

// ---------------------------------------------------------------------------------------------------------------------
struct CwObject {
	uint64_t rid = 0;
	uint64_t collider_id = 0;
	JPH::BodyID jid;
	int kind = CW_BODY_STATIC;
	JPH::ShapeRefC jolt_shape;
	Transform3D kinematic_transform;
	// a rigid body (CW_BODY_RIGID): JoltBody3D::total_gravity / total_linear_damp / total_angular_damp
	Vector3 total_gravity;
	float total_linear_damp = 0.0f;
	float total_angular_damp = 0.0f;
	bool added = false; // in the PhysicsSystem (Godot: not in the pending lists)
	bool alive = true;
};

struct CwShape {
	JPH::ShapeRefC ref;
	Vector3 aabb_pos, aabb_size; // JoltShape3D::get_aabb()
};

struct CwWorld {
	JPH::TempAllocatorMalloc temp_allocator;
	JPH::JobSystemSingleThreaded job_system{ JPH::cMaxPhysicsJobs };
	JoltLayers layers;
	JPH::PhysicsSystem physics_system;
	std::vector<CwObject *> objects;
	std::vector<CwShape *> shapes;
	std::vector<JPH::BodyID> pending;       // JoltSpace3D::pending_objects_sleeping
	std::vector<JPH::BodyID> pending_awake; // JoltSpace3D::pending_objects_awake
	~CwWorld() {
		for (CwObject *o : objects) delete o;
		for (CwShape *s : shapes) delete s;
	}
};

static std::once_flag g_init_flag;
// jolt_globals.cpp jolt_initialize()
static void cw_jolt_initialize() {
	JPH::RegisterDefaultAllocator();
	JPH::Factory::sInstance = new JPH::Factory();
	JPH::RegisterTypes();
	JoltCustomUserDataShape::register_type();
	JoltCustomDoubleSidedShape::register_type();
}


// Basis::determinant (core/math/basis.h)
static real_t basis_determinant(const Basis &b) {
	return b.rows[0][0] * (b.rows[1][1] * b.rows[2][2] - b.rows[2][1] * b.rows[1][2]) -
			b.rows[1][0] * (b.rows[0][1] * b.rows[2][2] - b.rows[2][1] * b.rows[0][2]) +
			b.rows[2][0] * (b.rows[0][1] * b.rows[1][2] - b.rows[1][1] * b.rows[0][2]);
}
// JOLT_ENSURE_SCALE_NOT_ZERO (DEBUG_ENABLED is defined in the editor build) + JoltMath::decompose
static void ensure_and_decompose(Transform3D &t, Vector3 &scale) {
	if (basis_determinant(t.basis) == 0.0f) t.basis = Basis();
	JoltMath::decompose(t, scale);
}

static inline Transform3D from_c(const CwXform &x) {
	Basis b(x.basis[0], x.basis[1], x.basis[2], x.basis[3], x.basis[4], x.basis[5], x.basis[6], x.basis[7], x.basis[8]);
	return Transform3D(b, Vector3(x.origin[0], x.origin[1], x.origin[2]));
}

// jolt_space_3d.cpp JoltSpace3D::JoltSpace3D
CwWorld *cw_world_new(void) {
	std::call_once(g_init_flag, cw_jolt_initialize);
	CwWorld *w = new CwWorld();
	w->physics_system.Init((JPH::uint)JoltProjectSettings::max_bodies, 0, (JPH::uint)JoltProjectSettings::max_body_pairs, (JPH::uint)JoltProjectSettings::max_contact_constraints, w->layers, w->layers, w->layers);

	JPH::PhysicsSettings settings;
	settings.mBaumgarte = JoltProjectSettings::baumgarte_stabilization_factor;
	settings.mSpeculativeContactDistance = JoltProjectSettings::speculative_contact_distance;
	settings.mPenetrationSlop = JoltProjectSettings::penetration_slop;
	settings.mLinearCastThreshold = JoltProjectSettings::ccd_movement_threshold;
	settings.mLinearCastMaxPenetration = JoltProjectSettings::ccd_max_penetration;
	settings.mBodyPairCacheMaxDeltaPositionSq = g_body_pair_cache_distance_sq();
	settings.mBodyPairCacheCosMaxDeltaRotationDiv2 = g_body_pair_cache_angle_cos_div2();
	settings.mNumVelocitySteps = (JPH::uint)JoltProjectSettings::simulation_velocity_steps;
	settings.mNumPositionSteps = (JPH::uint)JoltProjectSettings::simulation_position_steps;
	settings.mMinVelocityForRestitution = JoltProjectSettings::bounce_velocity_threshold;
	settings.mTimeBeforeSleep = JoltProjectSettings::sleep_time_threshold;
	settings.mPointVelocitySleepThreshold = JoltProjectSettings::sleep_velocity_threshold;
	settings.mUseBodyPairContactCache = JoltProjectSettings::body_pair_contact_cache_enabled;
	settings.mAllowSleeping = JoltProjectSettings::sleep_allowed;
	w->physics_system.SetPhysicsSettings(settings);
	w->physics_system.SetGravity(JPH::Vec3::sZero());
	// JoltSpace3D::JoltSpace3D: Godot's friction / restitution combine
	w->physics_system.SetCombineFriction([](const JPH::Body &p_body1, const JPH::SubShapeID &, const JPH::Body &p_body2, const JPH::SubShapeID &) {
		return Math::abs(MIN(p_body1.GetFriction(), p_body2.GetFriction()));
	});
	w->physics_system.SetCombineRestitution([](const JPH::Body &p_body1, const JPH::SubShapeID &, const JPH::Body &p_body2, const JPH::SubShapeID &) {
		return CLAMP(p_body1.GetRestitution() + p_body2.GetRestitution(), 0.0f, 1.0f);
	});
	return w;
}

void cw_world_free(CwWorld *w) { delete w; }

// ---------------------------------------------------------------------------------------------------------------------
// shapes (_build bodies)
static uint64_t register_shape(CwWorld *w, JPH::ShapeRefC ref, Vector3 aabb_pos, Vector3 aabb_size) {
	if (ref == nullptr) return 0;
	CwShape *s = new CwShape();
	s->ref = ref;
	s->aabb_pos = aabb_pos;
	s->aabb_size = aabb_size;
	w->shapes.push_back(s);
	return (uint64_t)w->shapes.size();
}
static CwShape *get_shape(CwWorld *w, uint64_t h) { return (h == 0 || h > w->shapes.size()) ? nullptr : w->shapes[h - 1]; }

// JoltShape3D::with_double_sided
static JPH::ShapeRefC with_double_sided(const JPH::Shape *p_shape, bool p_back_face_collision) {
	if (p_shape == nullptr) return nullptr;
	const JoltCustomDoubleSidedShapeSettings shape_settings(p_shape, p_back_face_collision);
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return nullptr;
	return shape_result.Get();
}
// JoltShape3D::with_user_data
static JPH::ShapeRefC with_user_data(const JPH::Shape *p_shape, uint64_t p_user_data) {
	JoltCustomUserDataShapeSettings shape_settings(p_shape);
	shape_settings.mUserData = (JPH::uint64)p_user_data;
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return nullptr;
	return shape_result.Get();
}
// JoltShape3D::with_basis_origin
static JPH::ShapeRefC with_basis_origin(const JPH::Shape *p_shape, const Basis &p_basis, const Vector3 &p_origin) {
	if (p_shape == nullptr) return nullptr;
	const JPH::RotatedTranslatedShapeSettings shape_settings(to_jolt(p_origin), to_jolt(p_basis), p_shape);
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return nullptr;
	return shape_result.Get();
}

// JoltBoxShape3D::_build (margin member default 0.04f); half_extents = BoxShape3D.size / 2
uint64_t cw_shape_box(CwWorld *w, const float he[3]) {
	const Vector3 half_extents(he[0], he[1], he[2]);
	const float margin = 0.04f;
	const Vector3::Axis min_axis = half_extents.x < half_extents.y ? (half_extents.x < half_extents.z ? Vector3::AXIS_X : Vector3::AXIS_Z) : (half_extents.y < half_extents.z ? Vector3::AXIS_Y : Vector3::AXIS_Z);
	const float min_half_extent = (float)half_extents[min_axis];
	const float actual_margin = MIN(margin, min_half_extent * JoltProjectSettings::collision_margin_fraction);
	const JPH::BoxShapeSettings shape_settings(to_jolt(half_extents), actual_margin);
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return 0;
	return register_shape(w, shape_result.Get(), -half_extents, half_extents * 2.0f);
}

// JoltCapsuleShape3D::_build
uint64_t cw_shape_capsule(CwWorld *w, float radius, float height) {
	if (radius <= 0.0f || height <= 0.0f || height < radius * 2.0f) return 0;
	const float half_height = height / 2.0f;
	const float cylinder_height = half_height - radius;
	const JPH::CapsuleShapeSettings shape_settings(cylinder_height, radius);
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return 0;
	const Vector3 half_extents(radius, height / 2.0f, radius);
	return register_shape(w, shape_result.Get(), -half_extents, half_extents * 2.0f);
}

// JoltSphereShape3D::_build
uint64_t cw_shape_sphere(CwWorld *w, float radius) {
	if (radius <= 0.0f) return 0;
	const JPH::SphereShapeSettings shape_settings(radius);
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return 0;
	const Vector3 half_extents(radius, radius, radius);
	return register_shape(w, shape_result.Get(), -half_extents, half_extents * 2.0f);
}

// AABB::expand_to folded over points (JoltConcavePolygonShape3D::_calculate_aabb and the convex one)
static void aabb_of_points(const float *p, uint32_t n, Vector3 &pos, Vector3 &size) {
	Vector3 begin(p[0], p[1], p[2]);
	Vector3 end = begin; // position + size(0)
	for (uint32_t i = 1; i < n; i++) {
		const Vector3 v(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
		Vector3 b = begin;
		Vector3 e = end;
		if (v.x < b.x) b.x = v.x;
		if (v.y < b.y) b.y = v.y;
		if (v.z < b.z) b.z = v.z;
		if (v.x > e.x) e.x = v.x;
		if (v.y > e.y) e.y = v.y;
		if (v.z > e.z) e.z = v.z;
		begin = b;
		end = e;
		// AABB::expand_to stores position = begin, size = end - begin; the next call recomputes end = position + size.
		Vector3 sz = end - begin;
		end = begin + sz;
	}
	pos = begin;
	size = end - begin;
}

// JoltConcavePolygonShape3D::_build
uint64_t cw_shape_concave(CwWorld *w, const float *faces, uint32_t vertex_count, int back_face_collision) {
	const int face_count = (int)vertex_count / 3;
	const int excess_vertex_count = (int)vertex_count % 3;
	if (vertex_count == 0) return 0;
	if (vertex_count < 3 || excess_vertex_count != 0) return 0;

	JPH::TriangleList jolt_faces;
	jolt_faces.reserve((size_t)face_count);
	JPH::uint32 triangle_index = 0;
	for (uint32_t i = 0; i < vertex_count; i += 3) {
		const float *v0 = faces + (i + 0) * 3;
		const float *v1 = faces + (i + 1) * 3;
		const float *v2 = faces + (i + 2) * 3;
		// Jolt uses a different winding order, so we swizzle the vertices to account for that.
		jolt_faces.emplace_back(JPH::Float3(v2[0], v2[1], v2[2]), JPH::Float3(v1[0], v1[1], v1[2]), JPH::Float3(v0[0], v0[1], v0[2]), 0, triangle_index++);
	}
	JPH::MeshShapeSettings shape_settings(jolt_faces);
	shape_settings.mActiveEdgeCosThresholdAngle = g_active_edge_threshold_cos();
	shape_settings.mPerTriangleUserData = JoltProjectSettings::enable_ray_cast_face_index;
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return 0;
	Vector3 pos, size;
	aabb_of_points(faces, vertex_count, pos, size);
	return register_shape(w, with_double_sided(shape_result.Get(), back_face_collision != 0), pos, size);
}

// JoltConvexPolygonShape3D::_build
uint64_t cw_shape_convex(CwWorld *w, const float *pts, uint32_t vertex_count) {
	if (vertex_count == 0 || vertex_count < 3) return 0;
	JPH::Array<JPH::Vec3> jolt_vertices;
	jolt_vertices.reserve((size_t)vertex_count);
	for (uint32_t i = 0; i < vertex_count; i++) jolt_vertices.emplace_back(pts[i * 3], pts[i * 3 + 1], pts[i * 3 + 2]);
	Vector3 pos, size;
	aabb_of_points(pts, vertex_count, pos, size);
	float shortest = size.x; // AABB::get_shortest_axis_size
	if (size.y < shortest) shortest = size.y;
	if (size.z < shortest) shortest = size.z;
	const float min_half_extent = shortest * 0.5f;
	const float margin = 0.04f;
	const float actual_margin = MIN(margin, min_half_extent * JoltProjectSettings::collision_margin_fraction);
	const JPH::ConvexHullShapeSettings shape_settings(jolt_vertices, actual_margin);
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return 0;
	return register_shape(w, shape_result.Get(), pos, size);
}

// JoltHeightMapShape3D::_build / _build_height_field / _build_mesh
static bool is_vertex_hole(const JPH::VertexList &v, int i) { const float h = v[(size_t)i].y; return h == FLT_MAX || Math::is_nan(h); }
static bool is_triangle_hole(const JPH::VertexList &v, int a, int b, int c) { return is_vertex_hole(v, a) || is_vertex_hole(v, b) || is_vertex_hole(v, c); }

static JPH::ShapeRefC heightmap_mesh(int width, int depth, const float *heights) {
	const int height_count = width * depth;
	const int quad_count_x = width - 1;
	const int quad_count_z = depth - 1;
	const int quad_count = quad_count_x * quad_count_z;
	const int triangle_count = quad_count * 2;
	JPH::VertexList vertices;
	vertices.reserve((size_t)height_count);
	JPH::IndexedTriangleList indices;
	indices.reserve((size_t)triangle_count);
	const float offset_x = (float)-quad_count_x / 2.0f;
	const float offset_z = (float)-quad_count_z / 2.0f;
	for (int z = 0; z < depth; ++z) {
		for (int x = 0; x < width; ++x) {
			const float vertex_x = offset_x + (float)x;
			const float vertex_y = (float)heights[z * width + x];
			const float vertex_z = offset_z + (float)z;
			vertices.emplace_back(vertex_x, vertex_y, vertex_z);
		}
	}
	for (int z = 0; z < quad_count_z; ++z) {
		for (int x = 0; x < quad_count_x; ++x) {
			const int index_lower_right = z * width + x;
			const int index_lower_left = z * width + (x + 1);
			const int index_upper_right = (z + 1) * width + x;
			const int index_upper_left = (z + 1) * width + (x + 1);
			if (!is_triangle_hole(vertices, index_lower_right, index_upper_right, index_lower_left)) indices.emplace_back(index_lower_right, index_upper_right, index_lower_left);
			if (!is_triangle_hole(vertices, index_lower_left, index_upper_right, index_upper_left)) indices.emplace_back(index_lower_left, index_upper_right, index_upper_left);
		}
	}
	JPH::MeshShapeSettings shape_settings(std::move(vertices), std::move(indices));
	shape_settings.mActiveEdgeCosThresholdAngle = g_active_edge_threshold_cos();
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return nullptr;
	return shape_result.Get();
}

static JPH::ShapeRefC heightmap_field(int width, int depth, const float *heights) {
	const int quad_count_x = width - 1;
	const int quad_count_y = depth - 1;
	const float offset_x = (float)-quad_count_x / 2.0f;
	const float offset_y = (float)-quad_count_y / 2.0f;
	std::vector<float> heights_rev((size_t)width * (size_t)depth);
	for (int z = 0; z < depth; ++z) {
		const int z_rev = (depth - 1) - z;
		const float *row = heights + (ptrdiff_t)(z * width);
		float *row_rev = heights_rev.data() + (ptrdiff_t)(z_rev * width);
		for (int x = 0; x < width; ++x) {
			const float height = row[x];
			row_rev[x] = Math::is_nan(height) ? FLT_MAX : (float)height;
		}
	}
	JPH::HeightFieldShapeSettings shape_settings(heights_rev.data(), JPH::Vec3(offset_x, 0, offset_y), JPH::Vec3::sOne(), (JPH::uint32)width);
	shape_settings.mBitsPerSample = shape_settings.CalculateBitsPerSampleForError(0.0f);
	shape_settings.mActiveEdgeCosThresholdAngle = g_active_edge_threshold_cos();
	const JPH::ShapeSettings::ShapeResult shape_result = shape_settings.Create();
	if (shape_result.HasError()) return nullptr;
	// JoltShape3D::with_scale(shape, Vector3(1, 1, -1))
	const JPH::ScaledShapeSettings scale_settings(shape_result.Get(), to_jolt(Vector3(1, 1, -1)));
	const JPH::ShapeSettings::ShapeResult scaled = scale_settings.Create();
	if (scaled.HasError()) return nullptr;
	return scaled.Get();
}

uint64_t cw_shape_heightmap(CwWorld *w, int32_t width, int32_t depth, const float *heights) {
	const int height_count = width * depth;
	if (height_count == 0) return 0;
	if (width < 2 || depth < 2) return 0;
	JPH::ShapeRefC inner;
	if (width != depth) {
		inner = heightmap_mesh(width, depth, heights);
	} else {
		const int block_size = 2; // Default of JPH::HeightFieldShapeSettings::mBlockSize
		const int block_count = width / block_size;
		inner = block_count < 2 ? heightmap_mesh(width, depth, heights) : heightmap_field(width, depth, heights);
	}
	// JoltHeightMapShape3D::_calculate_aabb
	const int quad_count_x = width - 1;
	const int quad_count_z = depth - 1;
	const float offset_x = (float)-quad_count_x / 2.0f;
	const float offset_z = (float)-quad_count_z / 2.0f;
	std::vector<float> pts;
	pts.reserve((size_t)height_count * 3);
	for (int z = 0; z < depth; ++z)
		for (int x = 0; x < width; ++x) {
			pts.push_back(offset_x + (float)x);
			pts.push_back((float)heights[z * width + x]);
			pts.push_back(offset_z + (float)z);
		}
	Vector3 pos, size;
	aabb_of_points(pts.data(), (uint32_t)height_count, pos, size);
	return register_shape(w, with_double_sided(inner, true), pos, size);
}

// ---------------------------------------------------------------------------------------------------------------------
// bodies
static JPH::BroadPhaseLayer body_broad_phase_layer(int kind, const CwShape *sh, const Transform3D &shape_xf, const Transform3D &body_xf) {
	if (kind == CW_BODY_AREA) return JoltBroadPhaseLayer::AREA_DETECTABLE; // JoltArea3D::_get_broad_phase_layer (monitorable)
	// JoltBody3D::_get_broad_phase_layer: BODY_MODE_KINEMATIC / BODY_MODE_RIGID / BODY_MODE_RIGID_LINEAR -> BODY_DYNAMIC
	if (kind == CW_BODY_KINEMATIC || kind == CW_BODY_RIGID) return JoltBroadPhaseLayer::BODY_DYNAMIC;
	// BODY_MODE_STATIC -> _is_big(): get_aabb().get_longest_axis_size() >= 1000
	// JoltShapeInstance3D::get_aabb = get_transform_scaled().xform(shape aabb); JoltShapedObject3D::get_aabb likewise.
	auto xform_aabb = [](const Transform3D &t, Vector3 pos, Vector3 size, Vector3 &out_pos, Vector3 &out_size) {
		Vector3 mn = pos;
		Vector3 mx = pos + size;
		Vector3 tmin, tmax;
		for (int i = 0; i < 3; i++) {
			tmin[i] = tmax[i] = t.origin[i];
			for (int j = 0; j < 3; j++) {
				real_t e = t.basis[i][j] * mn[j];
				real_t f = t.basis[i][j] * mx[j];
				if (e < f) { tmin[i] += e; tmax[i] += f; } else { tmin[i] += f; tmax[i] += e; }
			}
		}
		out_pos = tmin;
		out_size = tmax - tmin;
	};
	Vector3 p1, s1, p2, s2;
	xform_aabb(shape_xf, sh->aabb_pos, sh->aabb_size, p1, s1);
	xform_aabb(body_xf, p1, s1, p2, s2);
	float longest = s2.x;
	if (s2.y > longest) longest = s2.y;
	if (s2.z > longest) longest = s2.z;
	return longest >= 1000.0f ? JoltBroadPhaseLayer::BODY_STATIC_BIG : JoltBroadPhaseLayer::BODY_STATIC;
}

// JoltShapedObject3D::_try_build_shape / _try_build_single_shape (one shape, scale 1) + JoltShapeInstance3D::try_build
// + JoltBody3D::_add_to_space + JoltSpace3D::add_object
static uint64_t body_add(CwWorld *w, uint64_t shape, const CwXform *shape_xf, const CwXform *body_xf, int kind, uint32_t layer, uint32_t mask, uint64_t collider_id, const CwRigid *rigid) {
	CwShape *sh = get_shape(w, shape);
	if (sh == nullptr) return 0;
	// JoltShapedObject3D::add_shape: the shape's transform is decomposed (made orthonormal) and its scale kept
	Transform3D sxf = from_c(*shape_xf);
	Vector3 shape_scale;
	ensure_and_decompose(sxf, shape_scale);
	// JoltBody3D::set_transform (before the body is in the space): decomposed too; a body-level scale is not supported
	Transform3D bxf = from_c(*body_xf);
	Vector3 body_scale;
	ensure_and_decompose(bxf, body_scale);

	JPH::ShapeRefC jolt_sub_shape = with_user_data(sh->ref, 0); // shape instance id 0
	if (jolt_sub_shape == nullptr) return 0;
	if (shape_scale != Vector3(1, 1, 1)) {
		// JOLT_ENSURE_SCALE_VALID + JoltShape3D::with_scale
		const Vector3 valid = to_godot(jolt_sub_shape->MakeScaleValid(to_jolt(shape_scale)));
		const JPH::ScaledShapeSettings scale_settings(jolt_sub_shape, to_jolt(valid));
		const JPH::ShapeSettings::ShapeResult r = scale_settings.Create();
		if (r.HasError()) return 0;
		jolt_sub_shape = r.Get();
	}
	if (sxf != Transform3D()) jolt_sub_shape = with_basis_origin(jolt_sub_shape, sxf.basis, sxf.origin);
	if (jolt_sub_shape == nullptr) return 0;
	JPH::ShapeRefC jolt_shape = jolt_sub_shape;
	if (kind == CW_BODY_AREA) jolt_shape = with_double_sided(jolt_shape, true);
	if (kind == CW_BODY_RIGID && rigid->custom_center_of_mass) {
		// JoltShapedObject3D::_try_build_shape: JoltShape3D::with_center_of_mass(result, center_of_mass_custom)
		const Vector3 com(rigid->center_of_mass[0], rigid->center_of_mass[1], rigid->center_of_mass[2]);
		const Vector3 offset = com - to_godot(jolt_shape->GetCenterOfMass());
		if (offset != Vector3()) {
			const JPH::OffsetCenterOfMassShapeSettings com_settings(to_jolt(offset), jolt_shape);
			const JPH::ShapeSettings::ShapeResult r = com_settings.Create();
			if (r.HasError()) return 0;
			jolt_shape = r.Get();
		}
	}

	CwObject *o = new CwObject();
	o->rid = (uint64_t)w->objects.size() + 1;
	o->collider_id = collider_id;
	o->kind = kind;
	o->jolt_shape = jolt_shape;
	o->kinematic_transform = bxf;
	w->objects.push_back(o);

	JPH::BodyCreationSettings s;
	s.mUserData = reinterpret_cast<JPH::uint64>(o);
	s.mObjectLayer = w->layers.to_object_layer(body_broad_phase_layer(kind, sh, sxf, bxf), layer, mask);
	s.mPosition = to_jolt_r(bxf.origin);
	s.mRotation = to_jolt(bxf.basis);
	s.mMotionType = kind == CW_BODY_STATIC ? JPH::EMotionType::Static : kind == CW_BODY_RIGID ? JPH::EMotionType::Dynamic : JPH::EMotionType::Kinematic;
	s.mAllowedDOFs = JPH::EAllowedDOFs::All;
	if (kind == CW_BODY_RIGID && (rigid->locked_axes & 63) != 0) {
		// JoltBody3D::_calculate_allowed_dofs: every locked axis is taken out (all six locked: an error and All); Jolt's
		// BodyManager::AllocateBody then applies the DOFs to the mass properties (MotionProperties::SetMassProperties)
		const int allowed = 63 & ~rigid->locked_axes;
		if (allowed != 0) s.mAllowedDOFs = (JPH::EAllowedDOFs)allowed;
	}
	s.mAllowDynamicOrKinematic = true;
	s.mCollideKinematicVsNonDynamic = kind == CW_BODY_AREA; // reports_all_kinematic_contacts() is false for bodies
	s.mUseManifoldReduction = kind != CW_BODY_AREA;
	s.mAllowSleeping = kind == CW_BODY_RIGID ? (JoltProjectSettings::sleep_allowed && rigid->can_sleep != 0) : true;
	s.mLinearDamping = 0.0f;
	s.mAngularDamping = 0.0f;
	s.mMaxLinearVelocity = JoltProjectSettings::max_linear_velocity;
	s.mMaxAngularVelocity = 2700.0f * (float)(3.14159265358979323846 / 180.0);
	s.mFriction = 1.0f;
	s.mRestitution = 0.0f;
	if (kind == CW_BODY_AREA) {
		s.mIsSensor = true;
		s.mOverrideMassProperties = JPH::EOverrideMassProperties::MassAndInertiaProvided;
		s.mMassPropertiesOverride.mMass = 1.0f;
		s.mMassPropertiesOverride.mInertia = JPH::Mat44::sIdentity();
	} else {
		if (JoltProjectSettings::use_enhanced_internal_edge_removal_for_bodies) s.mEnhancedInternalEdgeRemoval = true;
		if (kind == CW_BODY_RIGID) {
			// JoltBody3D::_calculate_mass_properties: a set mass and no inertia -> the shape's, scaled to the mass
			JPH::MassProperties mp = jolt_shape->GetMassProperties();
			if (rigid->mass > 0) mp.ScaleToMass(rigid->mass);
			mp.mInertia(3, 3) = 1.0f;
			s.mOverrideMassProperties = JPH::EOverrideMassProperties::MassAndInertiaProvided;
			s.mMassPropertiesOverride = mp;
			s.mGravityFactor = rigid->gravity_scale;
			s.mMotionQuality = rigid->ccd ? JPH::EMotionQuality::LinearCast : JPH::EMotionQuality::Discrete;
			s.mFriction = rigid->friction;
			s.mRestitution = rigid->bounce;
			s.mLinearVelocity = JPH::Vec3(rigid->linear_velocity[0], rigid->linear_velocity[1], rigid->linear_velocity[2]);
		}
		if (kind == CW_BODY_KINEMATIC) {
			// JoltBody3D::_calculate_mass_properties: mass 1, inertia computed by the shape
			JPH::MassProperties mp = jolt_shape->GetMassProperties();
			mp.ScaleToMass(1.0f);
			mp.mInertia(3, 3) = 1.0f;
			s.mOverrideMassProperties = JPH::EOverrideMassProperties::MassAndInertiaProvided;
			s.mMassPropertiesOverride = mp;
		}
	}
	s.SetShape(jolt_shape);

	JPH::Body *b = w->physics_system.GetBodyInterfaceNoLock().CreateBody(s);
	if (b == nullptr) { o->alive = false; return o->rid; }
	o->jid = b->GetID();
	if (kind == CW_BODY_RIGID) {
		// JoltBody3D::_update_environmental_properties: the default area (physics/3d/default_gravity 9.8 along
		// default_gravity_vector (0, -1, 0), default_linear_damp 0.1, default_angular_damp 0.1), damp mode COMBINE
		o->total_gravity = Vector3(0.0f, -1.0f, 0.0f) * 9.8f;
		o->total_gravity *= b->GetMotionPropertiesUnchecked()->GetGravityFactor();
		o->total_linear_damp = 0.1f + rigid->linear_damp;
		o->total_angular_damp = 0.1f + rigid->angular_damp;
		w->pending_awake.push_back(o->jid);
	} else {
		w->pending.push_back(o->jid);
	}
	return o->rid;
}

uint64_t cw_body_add(CwWorld *w, uint64_t shape, const CwXform *shape_xf, const CwXform *body_xf, int kind, uint32_t layer, uint32_t mask, uint64_t collider_id) {
	if (kind == CW_BODY_RIGID) return 0;
	return body_add(w, shape, shape_xf, body_xf, kind, layer, mask, collider_id, nullptr);
}

uint64_t cw_body_add_rigid(CwWorld *w, uint64_t shape, const CwXform *shape_xf, const CwXform *body_xf, uint32_t layer, uint32_t mask, uint64_t collider_id, const CwRigid *rigid) {
	if (rigid == nullptr) return 0;
	return body_add(w, shape, shape_xf, body_xf, CW_BODY_RIGID, layer, mask, collider_id, rigid);
}

static CwObject *get_obj(CwWorld *w, uint64_t h) { return (h == 0 || h > w->objects.size()) ? nullptr : w->objects[h - 1]; }

// JoltSpace3D::flush_pending_objects
static void flush_list(CwWorld *w, std::vector<JPH::BodyID> &list, JPH::EActivation activation) {
	if (list.empty()) return;
	JPH::BodyInterface &bi = w->physics_system.GetBodyInterfaceNoLock();
	JPH::BodyInterface::AddState add_state = bi.AddBodiesPrepare(list.data(), (int)list.size());
	bi.AddBodiesFinalize(list.data(), (int)list.size(), add_state, activation);
	for (const JPH::BodyID &id : list) {
		JPH::Body *b = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(id);
		if (b) reinterpret_cast<CwObject *>(b->GetUserData())->added = true;
	}
	list.clear();
}
static void flush_pending(CwWorld *w) {
	flush_list(w, w->pending, JPH::EActivation::DontActivate);
	flush_list(w, w->pending_awake, JPH::EActivation::Activate);
}

// JoltBody3D::set_transform
void cw_body_set_transform(CwWorld *w, uint64_t h, const CwXform *xf) {
	CwObject *o = get_obj(w, h);
	if (o == nullptr || !o->alive) return;
	Transform3D t = from_c(*xf);
	Vector3 new_scale;
	ensure_and_decompose(t, new_scale);
	JPH::BodyInterface &bi = w->physics_system.GetBodyInterfaceNoLock();
	if (o->kind == CW_BODY_KINEMATIC) {
		o->kinematic_transform = t;
		if (o->added) bi.ActivateBody(o->jid); // _transform_changed -> wake_up
	} else if (o->kind == CW_BODY_RIGID) {
		// JoltBody3D::set_transform in the space: SetPositionAndRotation(..., Activate) (a rigid body wakes up)
		bi.SetPositionAndRotation(o->jid, to_jolt_r(t.origin), to_jolt(t.basis), JPH::EActivation::Activate);
	} else {
		bi.SetPositionAndRotation(o->jid, to_jolt_r(t.origin), to_jolt(t.basis), JPH::EActivation::DontActivate);
	}
}

// JoltBody3D::get_transform_unscaled (Transform3D(to_godot(GetRotation()), to_godot(GetPosition())))
int cw_body_get_transform(CwWorld *w, uint64_t h, CwXform *out) {
	CwObject *o = get_obj(w, h);
	if (o == nullptr || !o->alive) return 0;
	JPH::BodyInterface &bi = w->physics_system.GetBodyInterfaceNoLock();
	const Basis b = to_godot(bi.GetRotation(o->jid));
	const JPH::RVec3 p = bi.GetPosition(o->jid);
	for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) out->basis[r * 3 + c] = b.rows[r][c];
	out->origin[0] = (float)p.GetX(); out->origin[1] = (float)p.GetY(); out->origin[2] = (float)p.GetZ();
	return 1;
}

// JoltBody3D::set_linear_velocity (rigid, in the space): SetLinearVelocityClamped, then _motion_changed -> wake_up
void cw_body_set_linear_velocity(CwWorld *w, uint64_t h, const float v[3]) {
	CwObject *o = get_obj(w, h);
	if (o == nullptr || !o->alive || o->kind != CW_BODY_RIGID) return;
	JPH::Body *b = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(o->jid);
	if (b == nullptr) return;
	b->GetMotionPropertiesUnchecked()->SetLinearVelocityClamped(JPH::Vec3(v[0], v[1], v[2]));
	if (o->added) w->physics_system.GetBodyInterfaceNoLock().ActivateBody(o->jid);
}

void cw_body_get_linear_velocity(CwWorld *w, uint64_t h, float out[3]) {
	out[0] = out[1] = out[2] = 0.0f;
	CwObject *o = get_obj(w, h);
	if (o == nullptr || !o->alive || o->kind != CW_BODY_RIGID) return;
	JPH::Body *b = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(o->jid);
	if (b == nullptr) return;
	const JPH::Vec3 v = b->GetLinearVelocity();
	out[0] = v.GetX(); out[1] = v.GetY(); out[2] = v.GetZ();
}

// PhysicsMaterialOverride on a body (JoltBody3D::set_friction / set_bounce)
void cw_body_set_material(CwWorld *w, uint64_t h, float friction, float bounce) {
	CwObject *o = get_obj(w, h);
	if (o == nullptr || !o->alive) return;
	JPH::Body *b = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(o->jid);
	if (b == nullptr) return;
	b->SetFriction(friction);
	b->SetRestitution(bounce);
}

// JoltSpace3D::remove_object
void cw_body_remove(CwWorld *w, uint64_t h) {
	CwObject *o = get_obj(w, h);
	if (o == nullptr || !o->alive) return;
	JPH::BodyInterface &bi = w->physics_system.GetBodyInterfaceNoLock();
	bool in_pending = false;
	for (std::vector<JPH::BodyID> *list : { &w->pending, &w->pending_awake })
		for (size_t i = 0; i < list->size(); i++)
			if ((*list)[i] == o->jid) { (*list)[i] = list->back(); list->pop_back(); in_pending = true; break; }
	if (!in_pending) bi.RemoveBody(o->jid);
	bi.DestroyBody(o->jid);
	o->alive = false;
	o->added = false;
}

void cw_world_optimize(CwWorld *w) {
	flush_pending(w);
	w->physics_system.OptimizeBroadPhase();
}

// JoltSpace3D::step: pre_step of every active rigid body (JoltBody3D::pre_step: _move_kinematic for kinematic bodies,
// _integrate_forces for rigid ones), then PhysicsSystem::Update
void cw_world_step(CwWorld *w, float dt) {
	flush_pending(w);
	const JPH::BodyLockInterface &lock_iface = w->physics_system.GetBodyLockInterfaceNoLock();
	const JPH::BodyID *active = w->physics_system.GetActiveBodiesUnsafe(JPH::EBodyType::RigidBody);
	const JPH::uint32 active_count = w->physics_system.GetNumActiveBodies(JPH::EBodyType::RigidBody);
	for (JPH::uint32 i = 0; i < active_count; i++) {
		JPH::Body *b = lock_iface.TryGetBody(active[i]);
		if (b == nullptr) continue;
		CwObject *o = reinterpret_cast<CwObject *>(b->GetUserData());
		if (o == nullptr || !o->alive) continue;
		if (o->kind == CW_BODY_KINEMATIC) {
			// JoltBody3D::_move_kinematic
			b->SetLinearVelocity(JPH::Vec3::sZero());
			b->SetAngularVelocity(JPH::Vec3::sZero());
			const JPH::RVec3 current_position = b->GetPosition();
			const JPH::Quat current_rotation = b->GetRotation();
			const JPH::RVec3 new_position = to_jolt_r(o->kinematic_transform.origin);
			const JPH::Quat new_rotation = to_jolt(o->kinematic_transform.basis);
			if (new_position == current_position && new_rotation == current_rotation) continue;
			b->MoveKinematic(new_position, new_rotation, dt);
		} else if (o->kind == CW_BODY_RIGID) {
			// JoltBody3D::_integrate_forces (no custom integrator): Godot's damping first, then gravity as a force
			JPH::MotionProperties &motion_properties = *b->GetMotionPropertiesUnchecked();
			JPH::Vec3 linear_velocity = motion_properties.GetLinearVelocity();
			linear_velocity *= MAX(1.0f - o->total_linear_damp * dt, 0.0f);
			motion_properties.SetLinearVelocity(linear_velocity);
			JPH::Vec3 angular_velocity = motion_properties.GetAngularVelocity();
			angular_velocity *= MAX(1.0f - o->total_angular_damp * dt, 0.0f);
			motion_properties.SetAngularVelocity(angular_velocity);
			b->AddForce(to_jolt(o->total_gravity / motion_properties.GetInverseMass() + Vector3()));
			b->AddTorque(to_jolt(Vector3()));
		}
	}
	w->physics_system.Update(dt, 1, &w->temp_allocator, &w->job_system);
}

// ---------------------------------------------------------------------------------------------------------------------
// queries
// jolt_query_filter_3d.cpp
class CwQueryFilter : public JPH::BroadPhaseLayerFilter, public JPH::ObjectLayerFilter, public JPH::BodyFilter {
	CwWorld &world;
	std::unordered_set<uint64_t> excluded;
	uint32_t collision_mask;
	bool collide_with_bodies, collide_with_areas;

public:
	CwQueryFilter(CwWorld &w, uint32_t mask, bool bodies, bool areas, const uint64_t *ex, uint32_t ex_n) :
			world(w), collision_mask(mask), collide_with_bodies(bodies), collide_with_areas(areas) {
		for (uint32_t i = 0; i < ex_n; i++) excluded.insert(ex[i]);
	}
	virtual bool ShouldCollide(JPH::BroadPhaseLayer p_broad_phase_layer) const override {
		const JPH::BroadPhaseLayer::Type bpl = (JPH::BroadPhaseLayer::Type)p_broad_phase_layer;
		switch (bpl) {
			case (JPH::BroadPhaseLayer::Type)JoltBroadPhaseLayer::BODY_STATIC:
			case (JPH::BroadPhaseLayer::Type)JoltBroadPhaseLayer::BODY_STATIC_BIG:
			case (JPH::BroadPhaseLayer::Type)JoltBroadPhaseLayer::BODY_DYNAMIC:
				return collide_with_bodies;
			case (JPH::BroadPhaseLayer::Type)JoltBroadPhaseLayer::AREA_DETECTABLE:
			case (JPH::BroadPhaseLayer::Type)JoltBroadPhaseLayer::AREA_UNDETECTABLE:
				return collide_with_areas;
			default:
				return false;
		}
	}
	virtual bool ShouldCollide(JPH::ObjectLayer p_object_layer) const override {
		JPH::BroadPhaseLayer object_broad_phase_layer = JoltBroadPhaseLayer::BODY_STATIC;
		uint32_t object_collision_layer = 0;
		uint32_t object_collision_mask = 0;
		world.layers.from_object_layer(p_object_layer, object_broad_phase_layer, object_collision_layer, object_collision_mask);
		return (collision_mask & object_collision_layer) != 0;
	}
	virtual bool ShouldCollide(const JPH::BodyID &) const override { return true; }
	virtual bool ShouldCollideLocked(const JPH::Body &p_body) const override {
		CwObject *object = reinterpret_cast<CwObject *>(p_body.GetUserData());
		return /* (!picking || pickable) */ excluded.find(object->rid) == excluded.end();
	}
};

static inline const JPH::NarrowPhaseQuery &narrow(CwWorld *w) { return w->physics_system.GetNarrowPhaseQueryNoLock(); }
static inline CwObject *obj_of(const JPH::Body *b) { return reinterpret_cast<CwObject *>(b->GetUserData()); }
static inline CwObject *try_get_object(CwWorld *w, const JPH::BodyID &id) {
	const JPH::Body *b = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(id);
	return b ? obj_of(b) : nullptr;
}

// _collide_shape_queries
static void collide_shape_queries(CwWorld *w, const JPH::Shape *p_shape, JPH::Vec3Arg p_scale, JPH::RMat44Arg p_transform_com, const JPH::CollideShapeSettings &p_settings, JPH::RVec3Arg p_base_offset, JPH::CollideShapeCollector &p_collector, const CwQueryFilter &f) {
	if (JoltProjectSettings::use_enhanced_internal_edge_removal_for_queries) {
		narrow(w).CollideShapeWithInternalEdgeRemoval(p_shape, p_scale, p_transform_com, p_settings, p_base_offset, p_collector, f, f, f, JPH::ShapeFilter());
	} else {
		narrow(w).CollideShape(p_shape, p_scale, p_transform_com, p_settings, p_base_offset, p_collector, f, f, f, JPH::ShapeFilter());
	}
}

// _generate_manifold
static void generate_manifold(CwWorld *w, const JPH::CollideShapeResult &p_hit, JPH::ContactPoints &r_contact_points1, JPH::ContactPoints &r_contact_points2) {
	const JPH::PhysicsSettings &physics_settings = w->physics_system.GetPhysicsSettings();
	const JPH::Vec3 penetration_axis = p_hit.mPenetrationAxis.Normalized();
	JPH::ManifoldBetweenTwoFaces(p_hit.mContactPointOn1, p_hit.mContactPointOn2, penetration_axis, physics_settings.mManifoldTolerance, p_hit.mShape1Face, p_hit.mShape2Face, r_contact_points1, r_contact_points2 JPH_IF_DEBUG_RENDERER(, JPH::RVec3::sZero()));
	if (r_contact_points1.size() > 4) {
		JPH::PruneContactPoints(penetration_axis, r_contact_points1, r_contact_points2 JPH_IF_DEBUG_RENDERER(, JPH::RVec3::sZero()));
	}
}

// _cast_motion_impl
static bool cast_motion_impl(CwWorld *w, const JPH::Shape &p_jolt_shape, const Transform3D &p_transform_com, const Vector3 &p_scale, const Vector3 &p_motion, bool p_use_edge_removal, bool p_ignore_overlaps, const JPH::CollideShapeSettings &p_settings, const CwQueryFilter &filter, const JPH::ShapeFilter &p_shape_filter, real_t &r_closest_safe, real_t &r_closest_unsafe) {
	r_closest_safe = 1.0f;
	r_closest_unsafe = 1.0f;
	if (p_jolt_shape.GetType() != JPH::EShapeType::Convex) return false;

	const float motion_length = (float)p_motion.length();
	if (p_ignore_overlaps && motion_length == 0.0f) return false;

	const JPH::RMat44 transform_com = to_jolt_r(p_transform_com);
	const JPH::Vec3 scale = to_jolt(p_scale);
	const JPH::Vec3 motion = to_jolt(p_motion);
	const JPH::Vec3 motion_local = transform_com.Multiply3x3Transposed(motion);

	JPH::AABox aabb = p_jolt_shape.GetWorldSpaceBounds(transform_com, scale);
	JPH::AABox aabb_translated = aabb;
	aabb_translated.Translate(motion);
	aabb.Encapsulate(aabb_translated);

	JoltQueryCollectorAnyMulti<JPH::CollideShapeBodyCollector, 1024> aabb_collector;
	w->physics_system.GetBroadPhaseQuery().CollideAABox(aabb, aabb_collector, filter, filter);
	if (!aabb_collector.had_hit()) return false;

	const JPH::RVec3 base_offset = transform_com.GetTranslation();
	JoltCustomMotionShape motion_shape(static_cast<const JPH::ConvexShape &>(p_jolt_shape));

	auto collides = [&](const JPH::Body &p_other_body, float p_fraction) {
		motion_shape.set_motion(motion_local * p_fraction);
		const JPH::TransformedShape other_shape = p_other_body.GetTransformedShape();
		JoltQueryCollectorAny<JPH::CollideShapeCollector> collector;
		if (p_use_edge_removal) {
			JPH::CollideShapeSettings eier_settings = p_settings;
			eier_settings.mActiveEdgeMode = JPH::EActiveEdgeMode::CollideWithAll;
			eier_settings.mCollectFacesMode = JPH::ECollectFacesMode::CollectFaces;
			JPH::InternalEdgeRemovingCollector eier_collector(collector, JPH::cDefaultInternalEdgeRemovalVertexToleranceSq);
			other_shape.CollideShape(&motion_shape, scale, transform_com, eier_settings, base_offset, eier_collector, p_shape_filter);
			eier_collector.Flush();
		} else {
			other_shape.CollideShape(&motion_shape, scale, transform_com, p_settings, base_offset, collector, p_shape_filter);
		}
		return collector.had_hit();
	};

	// Figure out the number of steps we need in our binary search in order to achieve millimeter precision, within reason.
	const int step_count = CLAMP(int(std::log(1000.0f * motion_length) / (float)Math::LN2), 4, 16);

	bool collided = false;
	for (int i = 0; i < aabb_collector.get_hit_count(); ++i) {
		const JPH::BodyID other_jolt_id = aabb_collector.get_hit(i);
		if (!filter.ShouldCollide(other_jolt_id)) continue;
		const JPH::Body *other_jolt_body = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(other_jolt_id);
		if (!filter.ShouldCollideLocked(*other_jolt_body)) continue;
		if (!collides(*other_jolt_body, 1.0f)) continue;
		if (p_ignore_overlaps && collides(*other_jolt_body, 0.0f)) continue;

		float lo = 0.0f;
		float hi = 1.0f;
		float coeff = 0.5f;
		for (int j = 0; j < step_count; ++j) {
			const float fraction = lo + (hi - lo) * coeff;
			if (collides(*other_jolt_body, fraction)) {
				collided = true;
				hi = fraction;
				if (j == 0 || lo > 0.0f) coeff = 0.5f; else coeff = 0.25f;
			} else {
				lo = fraction;
				if (j == 0 || hi < 1.0f) coeff = 0.5f; else coeff = 0.75f;
			}
		}
		if (lo < r_closest_safe) {
			r_closest_safe = lo;
			r_closest_unsafe = hi;
		}
	}
	return collided;
}

// The common prologue of intersect_shape / cast_motion / collide_shape / rest_info: shape lookup, the
// JOLT_ENSURE_SCALE_NOT_ZERO (DEBUG_ENABLED, the editor build), JoltMath::decompose, JOLT_ENSURE_SCALE_VALID, translated_local(COM).
struct ShapeQuery {
	const CwShape *shape = nullptr;
	Transform3D transform;
	Transform3D transform_com;
	Vector3 scale;
};
static bool prepare_shape_query(CwWorld *w, uint64_t h, const CwXform *xf, ShapeQuery &q) {
	q.shape = get_shape(w, h);
	if (q.shape == nullptr) return false;
	q.transform = from_c(*xf);
	ensure_and_decompose(q.transform, q.scale);
	q.scale = to_godot(q.shape->ref->MakeScaleValid(to_jolt(q.scale))); // JoltShape3D::make_scale_valid
	const Vector3 com_scaled = to_godot(q.shape->ref->GetCenterOfMass());
	q.transform_com = q.transform.translated_local(com_scaled);
	return true;
}

int cw_ray(CwWorld *w, const float from_[3], const float to_[3], uint32_t mask, int with_bodies, int with_areas, int hit_back_faces, int hit_from_inside, const uint64_t *exclude, uint32_t exclude_n, CwRayHit *out) {
	flush_pending(w);
	const CwQueryFilter query_filter(*w, mask, with_bodies != 0, with_areas != 0, exclude, exclude_n);

	const JPH::RVec3 from = to_jolt_r(Vector3(from_[0], from_[1], from_[2]));
	const JPH::RVec3 to = to_jolt_r(Vector3(to_[0], to_[1], to_[2]));
	const JPH::Vec3 vector = JPH::Vec3(to - from);
	const JPH::RRayCast ray(from, vector);
	const JPH::EBackFaceMode back_face_mode = hit_back_faces ? JPH::EBackFaceMode::CollideWithBackFaces : JPH::EBackFaceMode::IgnoreBackFaces;

	JPH::RayCastSettings settings;
	settings.mTreatConvexAsSolid = hit_from_inside != 0;
	settings.mBackFaceModeTriangles = back_face_mode;

	JoltQueryCollectorClosest<JPH::CastRayCollector> collector;
	narrow(w).CastRay(ray, settings, collector, query_filter, query_filter, query_filter);
	if (!collector.had_hit()) return 0;

	const JPH::RayCastResult &hit = collector.get_hit();
	const JPH::BodyID &body_id = hit.mBodyID;
	const JPH::SubShapeID &sub_shape_id = hit.mSubShapeID2;
	const JPH::Body *body = w->physics_system.GetBodyLockInterfaceNoLock().TryGetBody(body_id);
	if (body == nullptr) return 0;
	CwObject *object = obj_of(body);

	const JPH::RVec3 position = ray.GetPointOnRay(hit.mFraction);
	JPH::Vec3 normal = JPH::Vec3::sZero();
	if (!hit_from_inside || hit.mFraction > 0.0f) {
		normal = body->GetWorldSpaceSurfaceNormal(sub_shape_id, position);
		// If we got a back-face normal we need to flip it.
		if (normal.Dot(vector) > 0) normal = -normal;
	}
	const Vector3 p = to_godot(position);
	const Vector3 n = to_godot(normal);
	out->position[0] = p.x; out->position[1] = p.y; out->position[2] = p.z;
	out->normal[0] = n.x; out->normal[1] = n.y; out->normal[2] = n.z;
	out->rid = object->rid;
	out->collider_id = object->collider_id;
	out->shape = 0;
	out->face_index = -1;
	return 1;
}

int cw_intersect_shape(CwWorld *w, uint64_t shape, const CwXform *xf, float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, CwShapeHit *out, int p_result_max) {
	if (p_result_max == 0) return 0;
	flush_pending(w);
	ShapeQuery q;
	if (!prepare_shape_query(w, shape, xf, q)) return 0;

	JPH::CollideShapeSettings settings;
	settings.mMaxSeparationDistance = margin;
	const CwQueryFilter query_filter(*w, mask, with_bodies != 0, with_areas != 0, exclude, exclude_n);
	JoltQueryCollectorAnyMulti<JPH::CollideShapeCollector, 32> collector(p_result_max);
	collide_shape_queries(w, q.shape->ref, to_jolt(q.scale), to_jolt_r(q.transform_com), settings, to_jolt_r(q.transform_com.origin), collector, query_filter);

	const int hit_count = collector.get_hit_count();
	for (int i = 0; i < hit_count; ++i) {
		const JPH::CollideShapeResult &hit = collector.get_hit(i);
		CwObject *object = try_get_object(w, hit.mBodyID2);
		if (object == nullptr) return 0;
		out[i].shape = 0;
		out[i].rid = object->rid;
		out[i].collider_id = object->collider_id;
	}
	return hit_count;
}

int cw_cast_motion(CwWorld *w, uint64_t shape, const CwXform *xf, const float motion[3], float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, float *safe, float *unsafe) {
	flush_pending(w);
	ShapeQuery q;
	if (!prepare_shape_query(w, shape, xf, q)) return 0;
	JPH::CollideShapeSettings settings;
	settings.mMaxSeparationDistance = margin;
	const CwQueryFilter query_filter(*w, mask, with_bodies != 0, with_areas != 0, exclude, exclude_n);
	real_t s = 1.0f, u = 1.0f;
	cast_motion_impl(w, *q.shape->ref, q.transform_com, q.scale, Vector3(motion[0], motion[1], motion[2]), JoltProjectSettings::use_enhanced_internal_edge_removal_for_queries, true, settings, query_filter, JPH::ShapeFilter(), s, u);
	*safe = s;
	*unsafe = u;
	return 1;
}

int cw_collide_shape(CwWorld *w, uint64_t shape, const CwXform *xf, float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, float *out_points, int p_result_max, int *out_count) {
	*out_count = 0;
	if (p_result_max == 0) return 0;
	flush_pending(w);
	ShapeQuery q;
	if (!prepare_shape_query(w, shape, xf, q)) return 0;

	JPH::CollideShapeSettings settings;
	settings.mCollectFacesMode = JPH::ECollectFacesMode::CollectFaces;
	settings.mMaxSeparationDistance = margin;
	const Vector3 &base_offset = q.transform_com.origin;
	const CwQueryFilter query_filter(*w, mask, with_bodies != 0, with_areas != 0, exclude, exclude_n);
	JoltQueryCollectorAnyMulti<JPH::CollideShapeCollector, 32> collector(p_result_max);
	collide_shape_queries(w, q.shape->ref, to_jolt(q.scale), to_jolt_r(q.transform_com), settings, to_jolt_r(base_offset), collector, query_filter);
	if (!collector.had_hit()) return 0;

	const int max_points = p_result_max * 2;
	int point_count = 0;
	auto put = [&](const Vector3 &v) { out_points[point_count * 3] = v.x; out_points[point_count * 3 + 1] = v.y; out_points[point_count * 3 + 2] = v.z; point_count++; };
	for (int i = 0; i < collector.get_hit_count(); ++i) {
		const JPH::CollideShapeResult &hit = collector.get_hit(i);
		const Vector3 penetration_axis = to_godot(hit.mPenetrationAxis.Normalized());
		const Vector3 margin_offset = penetration_axis * margin;
		JPH::ContactPoints contact_points1;
		JPH::ContactPoints contact_points2;
		generate_manifold(w, hit, contact_points1, contact_points2);
		for (JPH::uint j = 0; j < contact_points1.size(); ++j) {
			put(base_offset + to_godot(contact_points1[j]) + margin_offset);
			put(base_offset + to_godot(contact_points2[j]));
			if (point_count >= max_points) break;
		}
		if (point_count >= max_points) break;
	}
	*out_count = point_count / 2;
	return 1;
}

int cw_rest_info(CwWorld *w, uint64_t shape, const CwXform *xf, float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, CwRestInfo *out) {
	flush_pending(w);
	ShapeQuery q;
	if (!prepare_shape_query(w, shape, xf, q)) return 0;
	JPH::CollideShapeSettings settings;
	settings.mMaxSeparationDistance = margin;
	const Vector3 &base_offset = q.transform_com.origin;
	const CwQueryFilter query_filter(*w, mask, with_bodies != 0, with_areas != 0, exclude, exclude_n);
	JoltQueryCollectorClosest<JPH::CollideShapeCollector> collector;
	collide_shape_queries(w, q.shape->ref, to_jolt(q.scale), to_jolt_r(q.transform_com), settings, to_jolt_r(base_offset), collector, query_filter);
	if (!collector.had_hit()) return 0;

	const JPH::CollideShapeResult &hit = collector.get_hit();
	CwObject *object = try_get_object(w, hit.mBodyID2);
	if (object == nullptr) return 0;
	out->shape = 0;
	const Vector3 hit_point = base_offset + to_godot(hit.mContactPointOn2);
	const Vector3 normal = to_godot(-hit.mPenetrationAxis.Normalized());
	out->point[0] = hit_point.x; out->point[1] = hit_point.y; out->point[2] = hit_point.z;
	out->normal[0] = normal.x; out->normal[1] = normal.y; out->normal[2] = normal.z;
	out->rid = object->rid;
	out->collider_id = object->collider_id;
	return 1;
}
