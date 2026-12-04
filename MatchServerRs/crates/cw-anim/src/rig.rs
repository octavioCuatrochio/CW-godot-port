//! A Transform hierarchy in Godot space with the world cache of `Port/Engine/Transform.cs` (`UpdateCache`) and the setters the
//! player code uses (`position`, `rotation`, `eulerAngles`, `localPosition`). The world poses are recomputed in full, parents
//! first, whenever a local pose changed: the C# computes them lazily from the same locals with the same arithmetic.
use cw_data::xform::{self, Xf};
use cw_math::godot::{GBasis, GQuat, GVec3};
use cw_math::{Quaternion, Vector3};

/// One Transform of the hierarchy.
#[derive(Clone, Debug)]
pub struct Node {
    pub name: String,
    pub parent: Option<usize>,
    pub children: Vec<usize>,
    /// `g_LocalPosition`, `g_LocalRotation`, `g_LocalScale`.
    pub pos: GVec3,
    pub rot: GQuat,
    pub scl: GVec3,
    /// `m_CacheWorld`, `m_CacheRot`.
    world: Xf,
    world_rot: GQuat,
}

#[derive(Clone, Debug)]
pub struct Rig {
    pub nodes: Vec<Node>,
    dirty: bool,
}

/// `Transform.Unit` (`Transform.cs`).
pub fn unit(q: GQuat) -> GQuat { xform::unit(q) }

/// `Basis.Inverse()` (GodotSharp 4.x `Basis.cs`): cofactors scaled by 1/det.
pub fn basis_inverse(b: &GBasis) -> GBasis {
    let (r0, r1, r2) = (b.r0, b.r1, b.r2);
    let cofac00 = r1[1] * r2[2] - r1[2] * r2[1];
    let cofac10 = r1[2] * r2[0] - r1[0] * r2[2];
    let cofac20 = r1[0] * r2[1] - r1[1] * r2[0];
    let det = r0[0] * cofac00 + r0[1] * cofac10 + r0[2] * cofac20;
    let det_inv = 1.0f32 / det;
    let cofac01 = r0[2] * r2[1] - r0[1] * r2[2];
    let cofac02 = r0[1] * r1[2] - r0[2] * r1[1];
    let cofac11 = r0[0] * r2[2] - r0[2] * r2[0];
    let cofac12 = r0[2] * r1[0] - r0[0] * r1[2];
    let cofac21 = r0[1] * r2[0] - r0[0] * r2[1];
    let cofac22 = r0[0] * r1[1] - r0[1] * r1[0];
    GBasis {
        r0: [cofac00 * det_inv, cofac01 * det_inv, cofac02 * det_inv],
        r1: [cofac10 * det_inv, cofac11 * det_inv, cofac12 * det_inv],
        r2: [cofac20 * det_inv, cofac21 * det_inv, cofac22 * det_inv],
    }
}
fn rdot(r: [f32; 3], v: GVec3) -> f32 { (r[0] * v.x) + (r[1] * v.y) + (r[2] * v.z) }
/// `Transform3D.AffineInverse()`: the inverse basis and `basisInv * -Origin`.
pub fn affine_inverse(t: &Xf) -> Xf {
    let inv = basis_inverse(&t.basis);
    let o = t.origin.neg();
    Xf::new(inv, GVec3::new(rdot(inv.r0, o), rdot(inv.r1, o), rdot(inv.r2, o)))
}
/// `Quaternion.Inverse()` of a unit quaternion (Godot).
fn q_inverse(q: GQuat) -> GQuat { GQuat::new(-q.x, -q.y, -q.z, q.w) }

fn to_g(v: Vector3) -> GVec3 { GVec3::new(v.x, v.y, v.z) }
fn from_g(v: GVec3) -> Vector3 { Vector3::new(v.x, v.y, v.z) }
fn qg(q: Quaternion) -> GQuat { GQuat::new(q.x, q.y, q.z, q.w) }
fn qu(q: GQuat) -> Quaternion { Quaternion::new(q.x, q.y, q.z, q.w) }

impl Rig {
    pub fn new() -> Self { Self { nodes: Vec::new(), dirty: true } }
    /// Append a node (parents must be added before their children).
    pub fn add(&mut self, name: &str, parent: Option<usize>, pos: GVec3, rot: GQuat, scl: GVec3) -> usize {
        let i = self.nodes.len();
        let ident = Xf::new(xform::basis_identity(), GVec3::new(0.0, 0.0, 0.0));
        self.nodes.push(Node { name: name.to_string(), parent, children: Vec::new(), pos, rot, scl, world: ident, world_rot: GQuat::new(0.0, 0.0, 0.0, 1.0) });
        if let Some(p) = parent { self.nodes[p].children.push(i); }
        self.dirty = true;
        i
    }
    pub fn len(&self) -> usize { self.nodes.len() }
    pub fn is_empty(&self) -> bool { self.nodes.is_empty() }
    /// `Transform.Find(path)`: '/'-separated, direct name match per level (first child with that name); empty parts skipped.
    pub fn find(&self, from: usize, path: &str) -> Option<usize> {
        if path.is_empty() { return None; }
        let mut t = from;
        for part in path.split('/') {
            if part.is_empty() { continue; }
            let mut next = None;
            for &c in &self.nodes[t].children { if self.nodes[c].name == part { next = Some(c); break; } }
            t = next?;
        }
        Some(t)
    }
    /// `Utility.FindHierarchy(current, name)`: depth first, the node itself first, then each child in order.
    pub fn find_hierarchy(&self, current: usize, name: &str) -> Option<usize> {
        if self.nodes[current].name == name { return Some(current); }
        for &c in &self.nodes[current].children { if let Some(r) = self.find_hierarchy(c, name) { return Some(r); } }
        None
    }
    /// `Transform.IsChildOf` / ancestor walk helper: `x` or one of its parents is `anc`.
    pub fn is_under(&self, x: usize, anc: usize) -> bool {
        let mut t = Some(x);
        while let Some(i) = t { if i == anc { return true; } t = self.nodes[i].parent; }
        false
    }

    /// `Transform.UpdateCache` for every node: `local = T * R * S` (`Basis(rot.Normalized()) * Basis.FromScale(scale)`), world =
    /// parent world * local, world rotation = `Unit(parentRot * localRot)`.
    pub fn sync(&mut self) {
        if !self.dirty { return; }
        for i in 0..self.nodes.len() {
            let (pos, rot, scl, parent) = { let n = &self.nodes[i]; (n.pos, n.rot, n.scl, n.parent) };
            let local = Xf::new(xform::basis_mul(&GBasis::from_quat(rot.normalized()), &xform::basis_from_scale(scl)), pos);
            let (w, r) = match parent {
                Some(p) => { let pn = &self.nodes[p]; (pn.world.mul(&local), unit(pn.world_rot.mul_q(rot))) }
                None => (local, unit(rot)),
            };
            self.nodes[i].world = w;
            self.nodes[i].world_rot = r;
        }
        self.dirty = false;
    }
    /// `Transform.GodotWorld`.
    pub fn world(&mut self, i: usize) -> Xf { self.sync(); self.nodes[i].world }
    /// `Transform.GodotRotation`.
    pub fn world_rot(&mut self, i: usize) -> GQuat { self.sync(); self.nodes[i].world_rot }
    /// `Transform.position`.
    pub fn position(&mut self, i: usize) -> Vector3 { self.sync(); from_g(self.nodes[i].world.origin) }
    /// `Transform.rotation`.
    pub fn rotation(&mut self, i: usize) -> Quaternion { self.sync(); qu(self.nodes[i].world_rot) }
    /// `Transform.eulerAngles` (`rotation.eulerAngles`).
    pub fn euler_angles(&mut self, i: usize) -> Vector3 { self.rotation(i).euler_angles() }

    /// A write to a local pose (`Changed`): marks the world caches stale.
    pub fn mark_changed(&mut self) { self.dirty = true; }
    /// `Transform.localPosition = v`.
    pub fn set_local_position(&mut self, i: usize, v: Vector3) { self.nodes[i].pos = to_g(v); self.dirty = true; }
    /// `Transform.localRotation = q` (`Unit(ToGodot(q))`).
    pub fn set_local_rotation(&mut self, i: usize, q: Quaternion) { self.nodes[i].rot = unit(qg(q)); self.dirty = true; }
    /// `Transform.position = v`: the parent's `AffineInverse() * v` when there is a parent.
    pub fn set_position(&mut self, i: usize, v: Vector3) {
        let mut g = to_g(v);
        if let Some(p) = self.nodes[i].parent { self.sync(); g = affine_inverse(&self.nodes[p].world).xform(g); }
        self.nodes[i].pos = g;
        self.dirty = true;
    }
    /// `Transform.rotation = q`: `Unit(q)`, then `parentRot.Inverse() * q` and `Unit` again.
    pub fn set_rotation(&mut self, i: usize, q: Quaternion) {
        let mut g = unit(qg(q));
        if let Some(p) = self.nodes[i].parent { self.sync(); g = q_inverse(self.nodes[p].world_rot).mul_q(g); }
        self.nodes[i].rot = unit(g);
        self.dirty = true;
    }
    /// `Transform.eulerAngles = e` (`rotation = Quaternion.Euler(e)`).
    pub fn set_euler_angles(&mut self, i: usize, e: Vector3) { self.set_rotation(i, Quaternion::euler_v(e)); }
    /// `Transform.localPosition` read as the game sees it.
    pub fn local_position(&self, i: usize) -> Vector3 { from_g(self.nodes[i].pos) }
    /// `Transform.TransformPoint(v)` (`GodotWorld.xform`).
    pub fn transform_point(&mut self, i: usize, v: Vector3) -> Vector3 { self.sync(); from_g(self.nodes[i].world.xform(to_g(v))) }
    /// `Transform.localRotation` read as the game sees it.
    pub fn local_rotation(&self, i: usize) -> Quaternion { qu(self.nodes[i].rot) }
    /// `Transform.localEulerAngles` get: `m_LocalRotation.eulerAngles`
    pub fn local_euler_angles(&self, i: usize) -> Vector3 { qu(self.nodes[i].rot).euler_angles() }
    /// `Transform.localEulerAngles` set: `m_LocalRotation = Quaternion.Euler(value)` (no `Unit`, unlike `localRotation`)
    pub fn set_local_euler_angles(&mut self, i: usize, e: Vector3) { self.nodes[i].rot = qg(Quaternion::euler_v(e)); self.dirty = true; }
}

impl Default for Rig { fn default() -> Self { Self::new() } }
