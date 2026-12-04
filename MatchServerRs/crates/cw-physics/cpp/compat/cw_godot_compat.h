// Stand-ins for the Godot core types the vendored modules/jolt_physics files use (Godot 4.7.2-stable, ed1daf0bf).
// Bodies of the maths functions are copied from core/math/{vector3,quaternion,basis,transform_3d}.{h,cpp} and
// core/typedefs.h; real_t = float (Godot's default single-precision build, which the Arch package uses).
// Original code: Copyright (c) 2014-present Godot Engine contributors, (c) 2007-2014 Juan Linietsky, Ariel Manzur;
// MIT licence (see ../godot_jolt/LICENSE-godot.txt).
#pragma once

#include <cmath>
#include <cstdint>
#include <cstddef>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <algorithm>
#include <unordered_map>
#include <unordered_set>
#include <vector>

typedef float real_t;
typedef uint64_t RID;   // core/templates/rid.h is a wrapper over a uint64 id; only its value is used here

#define _FORCE_INLINE_ inline __attribute__((always_inline))
#define _ALWAYS_INLINE_ inline __attribute__((always_inline))
#define unlikely(x) __builtin_expect(!!(x), 0)
#define likely(x) __builtin_expect(!!(x), 1)
#define CMP_EPSILON 0.00001   // core/math/math_defs.h
#ifndef MIN
#define MIN(m_a, m_b) (((m_a) < (m_b)) ? (m_a) : (m_b))
#endif
#ifndef MAX
#define MAX(m_a, m_b) (((m_a) > (m_b)) ? (m_a) : (m_b))
#endif
#define CLAMP(m_a, m_min, m_max) (((m_a) < (m_min)) ? (m_min) : (((m_a) > (m_max)) ? (m_max) : (m_a)))

// core/typedefs.h
#undef SIGN
template <typename T>
constexpr const T SIGN(const T m_v) {
	return m_v > 0 ? +1.0f : (m_v < 0 ? -1.0f : 0.0f);
}

// Error macros: Godot prints and returns; the stand-ins only return (the C API reports failures through return codes).
#define ERR_FAIL_COND(m_cond) do { if (unlikely(m_cond)) return; } while (0)
#define ERR_FAIL_COND_V(m_cond, m_retval) do { if (unlikely(m_cond)) return m_retval; } while (0)
#define ERR_FAIL_COND_V_MSG(m_cond, m_retval, m_msg) do { if (unlikely(m_cond)) return m_retval; } while (0)
#define ERR_FAIL_NULL_V(m_param, m_retval) do { if (unlikely((m_param) == nullptr)) return m_retval; } while (0)
#define ERR_FAIL_V_MSG(m_retval, m_msg) do { return m_retval; } while (0)
#define ERR_FAIL_MSG(m_msg) do { return; } while (0)
#define ERR_CONTINUE(m_cond) if (unlikely(m_cond)) continue

namespace Math {
constexpr double LN2 = 0.6931471805599453094172321215;
_ALWAYS_INLINE_ float sqrt(float x) { return ::sqrtf(x); }
_ALWAYS_INLINE_ double sqrt(double x) { return ::sqrt(x); }
_ALWAYS_INLINE_ float abs(float x) { return ::fabsf(x); }
_ALWAYS_INLINE_ float cos(float x) { return ::cosf(x); }
_ALWAYS_INLINE_ bool is_nan(float x) { return std::isnan(x); }
_ALWAYS_INLINE_ bool is_equal_approx(float l, float r, float tol) { if (l == r) return true; return abs(l - r) < tol; }
_ALWAYS_INLINE_ bool is_equal_approx(float l, float r) {
	if (l == r) return true;
	float tolerance = (float)CMP_EPSILON * abs(l);
	if (tolerance < (float)CMP_EPSILON) tolerance = (float)CMP_EPSILON;
	return abs(l - r) < tolerance;
}
} // namespace Math

struct Vector3 {
	enum Axis { AXIS_X, AXIS_Y, AXIS_Z };
	real_t x = 0, y = 0, z = 0;
	constexpr Vector3() = default;
	constexpr Vector3(real_t p_x, real_t p_y, real_t p_z) : x(p_x), y(p_y), z(p_z) {}
	real_t &operator[](int i) { return (&x)[i]; }
	const real_t &operator[](int i) const { return (&x)[i]; }
	real_t dot(const Vector3 &p_v) const { return x * p_v.x + y * p_v.y + z * p_v.z; }
	Vector3 cross(const Vector3 &p_v) const { return Vector3((y * p_v.z) - (z * p_v.y), (z * p_v.x) - (x * p_v.z), (x * p_v.y) - (y * p_v.x)); }
	real_t length_squared() const { real_t x2 = x * x; real_t y2 = y * y; real_t z2 = z * z; return x2 + y2 + z2; }
	real_t length() const { real_t x2 = x * x; real_t y2 = y * y; real_t z2 = z * z; return Math::sqrt(x2 + y2 + z2); }
	bool is_finite() const { return std::isfinite(x) && std::isfinite(y) && std::isfinite(z); }
	void normalize() {
		if (!is_finite()) { x = y = z = 0; return; }
		real_t l = length_squared();
		if (l == 0) { x = y = z = 0; } else { l = Math::sqrt(l); x /= l; y /= l; z /= l; }
	}
	Vector3 normalized() const { Vector3 v = *this; v.normalize(); return v; }
	bool is_equal_approx(const Vector3 &p) const { return Math::is_equal_approx(x, p.x) && Math::is_equal_approx(y, p.y) && Math::is_equal_approx(z, p.z); }
	Vector3 &operator+=(const Vector3 &v) { x += v.x; y += v.y; z += v.z; return *this; }
	Vector3 operator+(const Vector3 &v) const { return Vector3(x + v.x, y + v.y, z + v.z); }
	Vector3 &operator-=(const Vector3 &v) { x -= v.x; y -= v.y; z -= v.z; return *this; }
	Vector3 operator-(const Vector3 &v) const { return Vector3(x - v.x, y - v.y, z - v.z); }
	Vector3 &operator*=(const Vector3 &v) { x *= v.x; y *= v.y; z *= v.z; return *this; }
	Vector3 operator*(const Vector3 &v) const { return Vector3(x * v.x, y * v.y, z * v.z); }
	Vector3 &operator*=(real_t s) { x *= s; y *= s; z *= s; return *this; }
	Vector3 operator*(real_t s) const { return Vector3(x * s, y * s, z * s); }
	Vector3 &operator/=(real_t s) { x /= s; y /= s; z /= s; return *this; }
	Vector3 operator/(real_t s) const { return Vector3(x / s, y / s, z / s); }
	Vector3 operator-() const { return Vector3(-x, -y, -z); }
	bool operator==(const Vector3 &v) const { return x == v.x && y == v.y && z == v.z; }
	bool operator!=(const Vector3 &v) const { return x != v.x || y != v.y || z != v.z; }
};
inline Vector3 operator*(float p_scalar, const Vector3 &p_vec) { return p_vec * p_scalar; }

struct Quaternion {
	real_t x = 0, y = 0, z = 0, w = 1;
	constexpr Quaternion() = default;
	constexpr Quaternion(real_t p_x, real_t p_y, real_t p_z, real_t p_w) : x(p_x), y(p_y), z(p_z), w(p_w) {}
	real_t dot(const Quaternion &q) const { return x * q.x + y * q.y + z * q.z + w * q.w; }
	real_t length_squared() const { return dot(*this); }
	real_t length() const { return Math::sqrt(length_squared()); }
	Quaternion operator*(real_t s) const { return Quaternion(x * s, y * s, z * s, w * s); }
	Quaternion operator/(real_t s) const { return *this * (1 / s); }
	Quaternion normalized() const { return *this / length(); }
};

struct Basis {
	Vector3 rows[3] = { Vector3(1, 0, 0), Vector3(0, 1, 0), Vector3(0, 0, 1) };
	Basis() = default;
	Basis(real_t xx, real_t xy, real_t xz, real_t yx, real_t yy, real_t yz, real_t zx, real_t zy, real_t zz) { set(xx, xy, xz, yx, yy, yz, zx, zy, zz); }
	Basis(const Vector3 &p_x_axis, const Vector3 &p_y_axis, const Vector3 &p_z_axis) { set_column(0, p_x_axis); set_column(1, p_y_axis); set_column(2, p_z_axis); }
	// Basis::set_quaternion (core/math/basis.cpp)
	explicit Basis(const Quaternion &q) {
		real_t d = q.length_squared();
		real_t s = 2.0f / d;
		real_t xs = q.x * s, ys = q.y * s, zs = q.z * s;
		real_t wx = q.w * xs, wy = q.w * ys, wz = q.w * zs;
		real_t xx = q.x * xs, xy = q.x * ys, xz = q.x * zs;
		real_t yy = q.y * ys, yz = q.y * zs, zz = q.z * zs;
		set(1.0f - (yy + zz), xy - wz, xz + wy,
				xy + wz, 1.0f - (xx + zz), yz - wx,
				xz - wy, yz + wx, 1.0f - (xx + yy));
	}
	void set(real_t xx, real_t xy, real_t xz, real_t yx, real_t yy, real_t yz, real_t zx, real_t zy, real_t zz) {
		rows[0][0] = xx; rows[0][1] = xy; rows[0][2] = xz;
		rows[1][0] = yx; rows[1][1] = yy; rows[1][2] = yz;
		rows[2][0] = zx; rows[2][1] = zy; rows[2][2] = zz;
	}
	Vector3 &operator[](int i) { return rows[i]; }
	const Vector3 &operator[](int i) const { return rows[i]; }
	Vector3 get_column(int i) const { return Vector3(rows[0][i], rows[1][i], rows[2][i]); }
	void set_column(int i, const Vector3 &v) { rows[0][i] = v.x; rows[1][i] = v.y; rows[2][i] = v.z; }
	Vector3 xform(const Vector3 &v) const { return Vector3(rows[0].dot(v), rows[1].dot(v), rows[2].dot(v)); }
	Basis scaled_local(const Vector3 &p_scale) const { Basis m = *this; m.rows[0] *= p_scale; m.rows[1] *= p_scale; m.rows[2] *= p_scale; return m; }
	// Basis::get_quaternion (core/math/basis.cpp)
	Quaternion get_quaternion() const {
		Basis m = *this;
		real_t trace = m.rows[0][0] + m.rows[1][1] + m.rows[2][2];
		real_t temp[4];
		if (trace > 0.0f) {
			real_t s = Math::sqrt(trace + 1.0f);
			temp[3] = (s * 0.5f);
			s = 0.5f / s;
			temp[0] = ((m.rows[2][1] - m.rows[1][2]) * s);
			temp[1] = ((m.rows[0][2] - m.rows[2][0]) * s);
			temp[2] = ((m.rows[1][0] - m.rows[0][1]) * s);
		} else {
			int i = m.rows[0][0] < m.rows[1][1] ? (m.rows[1][1] < m.rows[2][2] ? 2 : 1) : (m.rows[0][0] < m.rows[2][2] ? 2 : 0);
			int j = (i + 1) % 3;
			int k = (i + 2) % 3;
			real_t s = Math::sqrt(m.rows[i][i] - m.rows[j][j] - m.rows[k][k] + 1.0f);
			temp[i] = s * 0.5f;
			s = 0.5f / s;
			temp[3] = (m.rows[k][j] - m.rows[j][k]) * s;
			temp[j] = (m.rows[j][i] + m.rows[i][j]) * s;
			temp[k] = (m.rows[k][i] + m.rows[i][k]) * s;
		}
		return Quaternion(temp[0], temp[1], temp[2], temp[3]);
	}
	bool operator==(const Basis &o) const { return rows[0] == o.rows[0] && rows[1] == o.rows[1] && rows[2] == o.rows[2]; }
	bool operator!=(const Basis &o) const { return !(*this == o); }
};

struct Transform3D {
	Basis basis;
	Vector3 origin;
	Transform3D() = default;
	Transform3D(const Basis &b, const Vector3 &o) : basis(b), origin(o) {}
	Transform3D scaled_local(const Vector3 &s) const { return Transform3D(basis.scaled_local(s), origin); }
	Transform3D translated(const Vector3 &t) const { return Transform3D(basis, origin + t); }
	Transform3D translated_local(const Vector3 &t) const { return Transform3D(basis, origin + basis.xform(t)); }
	bool operator==(const Transform3D &o) const { return basis == o.basis && origin == o.origin; }
	bool operator!=(const Transform3D &o) const { return !(*this == o); }
};

template <typename T>
struct LocalVector {
	std::vector<T> v;
	void resize(uint32_t n) { v.resize(n); }
	uint32_t size() const { return (uint32_t)v.size(); }
	T &operator[](uint32_t i) { return v[i]; }
	const T &operator[](uint32_t i) const { return v[i]; }
};

template <typename K, typename V>
struct HashMap {
	struct Entry { const K &key; V &value; };
	std::unordered_map<K, V> m;
	struct Iterator {
		typename std::unordered_map<K, V>::iterator it;
		V &value_ref() { return it->second; }
		struct Proxy { typename std::unordered_map<K, V>::iterator it; V &value; Proxy(typename std::unordered_map<K, V>::iterator i) : it(i), value(i->second) {} Proxy *operator->() { return this; } };
		Proxy operator->() const { return Proxy(it); }
		bool operator==(const Iterator &o) const { return it == o.it; }
		bool operator!=(const Iterator &o) const { return it != o.it; }
	};
	Iterator find(const K &k) { return Iterator{ m.find(k) }; }
	Iterator end() { return Iterator{ m.end() }; }
	V &operator[](const K &k) { return m[k]; }
};
