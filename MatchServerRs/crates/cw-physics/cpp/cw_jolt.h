// Plain C API over the Godot 4.7.2 Jolt module's space + queries (see cw_jolt.cpp). All floats are f32; a transform is
// 9 basis floats (row-major, Godot's Basis::rows) followed by 3 origin floats.
#pragma once
#include <stdint.h>
#ifdef __cplusplus
extern "C" {
#endif

typedef struct CwWorld CwWorld;
typedef struct { float basis[9]; float origin[3]; } CwXform;

enum { CW_BODY_STATIC = 0, CW_BODY_KINEMATIC = 1, CW_BODY_AREA = 2, CW_BODY_RIGID = 3 };

// A RigidBody3D in BODY_MODE_RIGID (JoltBody3D): mass, damp (added to the default area's, COMBINE), gravity scale, CCD,
// the PhysicsMaterialOverride (friction, bounce), the initial linear velocity, CenterOfMassMode.Custom.
typedef struct {
	float mass;
	float linear_damp;
	float angular_damp;
	float gravity_scale;
	int32_t ccd;
	int32_t can_sleep;
	float friction;
	float bounce;
	float linear_velocity[3];
	int32_t custom_center_of_mass;
	float center_of_mass[3];
	// AxisLockLinearX/Y/Z, AxisLockAngularX/Y/Z as bits 0..5 (JoltBody3D::_calculate_allowed_dofs clears the locked DOFs)
	int32_t locked_axes;
} CwRigid;

typedef struct {
	float position[3];
	float normal[3];
	uint64_t collider_id; // the id given to cw_body_add
	uint64_t rid;         // the body handle
	int32_t shape;        // always 0 (one shape per body)
	int32_t face_index;   // -1 (enable_ray_cast_face_index is off)
} CwRayHit;

typedef struct {
	uint64_t collider_id;
	uint64_t rid;
	int32_t shape;
} CwShapeHit;

typedef struct {
	float point[3];
	float normal[3];
	uint64_t collider_id;
	uint64_t rid;
	int32_t shape;
} CwRestInfo;

CwWorld *cw_world_new(void);
void cw_world_free(CwWorld *w);

// Shapes: handles are non-zero; 0 = failed to build (Godot's try_build returned null).
uint64_t cw_shape_box(CwWorld *w, const float half_extents[3]);
uint64_t cw_shape_capsule(CwWorld *w, float radius, float height);
uint64_t cw_shape_sphere(CwWorld *w, float radius);
uint64_t cw_shape_concave(CwWorld *w, const float *faces_xyz, uint32_t vertex_count, int back_face_collision);
uint64_t cw_shape_convex(CwWorld *w, const float *points_xyz, uint32_t vertex_count);
uint64_t cw_shape_heightmap(CwWorld *w, int32_t width, int32_t depth, const float *heights);

// Bodies: one shape each, at `shape_xf` relative to the body. Returns the handle (RID), 0 on failure.
uint64_t cw_body_add(CwWorld *w, uint64_t shape, const CwXform *shape_xf, const CwXform *body_xf, int kind, uint32_t layer, uint32_t mask, uint64_t collider_id);
uint64_t cw_body_add_rigid(CwWorld *w, uint64_t shape, const CwXform *shape_xf, const CwXform *body_xf, uint32_t layer, uint32_t mask, uint64_t collider_id, const CwRigid *rigid);
void cw_body_set_transform(CwWorld *w, uint64_t body, const CwXform *xf);
int cw_body_get_transform(CwWorld *w, uint64_t body, CwXform *out);
void cw_body_set_linear_velocity(CwWorld *w, uint64_t body, const float v[3]);
void cw_body_get_linear_velocity(CwWorld *w, uint64_t body, float out[3]);
void cw_body_set_material(CwWorld *w, uint64_t body, float friction, float bounce);
void cw_body_remove(CwWorld *w, uint64_t body);
// JoltSpace3D::step: pre-step (kinematic bodies move to their last set transform) then PhysicsSystem::Update.
void cw_world_step(CwWorld *w, float dt);
void cw_world_optimize(CwWorld *w);

// Queries (PhysicsDirectSpaceState3D). `exclude` are body handles.
int cw_ray(CwWorld *w, const float from[3], const float to[3], uint32_t mask, int with_bodies, int with_areas, int hit_back_faces, int hit_from_inside, const uint64_t *exclude, uint32_t exclude_n, CwRayHit *out);
int cw_intersect_shape(CwWorld *w, uint64_t shape, const CwXform *xf, float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, CwShapeHit *out, int max_results);
// returns 1 and fills safe/unsafe (Godot returns an empty array on failure -> 0)
int cw_cast_motion(CwWorld *w, uint64_t shape, const CwXform *xf, const float motion[3], float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, float *safe, float *unsafe);
int cw_rest_info(CwWorld *w, uint64_t shape, const CwXform *xf, float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, CwRestInfo *out);
// collide_shape: out_points has room for 2*max_results xyz triples; returns 1 on a hit, count of point pairs in *out_count
int cw_collide_shape(CwWorld *w, uint64_t shape, const CwXform *xf, float margin, uint32_t mask, int with_bodies, int with_areas, const uint64_t *exclude, uint32_t exclude_n, float *out_points, int max_results, int *out_count);

#ifdef __cplusplus
}
#endif
