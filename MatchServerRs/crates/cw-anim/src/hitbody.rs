//! `HitBody`: the per-tick history of the 11 hit capsules + proxy and the lag-compensated ray test. Ported from
//! `Game/Assembly-CSharp/HitBody.cs` (`Add`, `RaycastAll`, `GetHitInfoUnit`, `SetHitInfoUnit`), `HitInfo.cs` / `HitInfoUnit.cs`,
//! `ClassArray.cs` (`Add`, `Length`, indexer) and `ArrayUtility.cs` (`Interpolate`).
use crate::capsule::{capsule_cast_all, distance_point_line, CapsuleDef, Ray};
use crate::rig::Rig;
use cw_math::{Quaternion, Vector3};
use std::collections::VecDeque;

/// The 11 capsules in `HitBody.RaycastAll` order (`HitBody` fields `NPC_*`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum HitBone { Pelvis, LThigh, LCalf, RThigh, RCalf, Spine1, LUpperArm, LForearm, RUpperArm, RForearm, Head }
impl HitBone {
    pub const ALL: [HitBone; 11] = [HitBone::Pelvis, HitBone::LThigh, HitBone::LCalf, HitBone::RThigh, HitBone::RCalf, HitBone::Spine1,
        HitBone::LUpperArm, HitBone::LForearm, HitBone::RUpperArm, HitBone::RForearm, HitBone::Head];
    pub fn index(self) -> usize { self as usize }
    /// The `HitBody` field name (the oracle's `state.jsonl` `hit` key).
    pub fn field(self) -> &'static str {
        match self {
            HitBone::Pelvis => "NPC_Pelvis", HitBone::LThigh => "NPC_L_Thigh", HitBone::LCalf => "NPC_L_Calf", HitBone::RThigh => "NPC_R_Thigh",
            HitBone::RCalf => "NPC_R_Calf", HitBone::Spine1 => "NPC_Spine1", HitBone::LUpperArm => "NPC_L_UpperArm", HitBone::LForearm => "NPC_L_Forearm",
            HitBone::RUpperArm => "NPC_R_UpperArm", HitBone::RForearm => "NPC_R_Forearm", HitBone::Head => "NPC_Head",
        }
    }
}

/// `HitInfoUnit`: `capsule.position` and `capsule.rotation.eulerAngles`.
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct HitInfoUnit { pub pos: Vector3, pub euler: Vector3 }

/// `HitInfo`: one tick's snapshot (`Time` = server time).
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct HitInfo { pub proxy: HitInfoUnit, pub units: [HitInfoUnit; 11], pub time: f32 }

/// A hit as `HitBody.SetHitInfoUnit` hands it to the caller (`eRaycastHit` with `transform` = the capsule, `MaterialName` "blood").
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct RayHit { pub point: Vector3, pub distance: f32, pub bone: HitBone }
/// `eRaycastHit.MaterialName` set by `HitBody`.
pub const MATERIAL_NAME: &str = "blood";

/// `ArrayUtility.Interpolate`: `(child, father, k)` indices into a time-ordered history of `len` entries: the pair around
/// `interpolate_time` and the blend factor (`k = 1` and both the last entry when there is none or fewer than two).
pub fn interpolate(len: usize, time_at: impl Fn(usize) -> f32, interpolate_time: f32) -> (usize, usize, f32) {
    let mut father = len - 1;
    let mut child = len - 1;
    let mut k = 1.0f32;
    if len < 2 { return (child, father, k); }
    for i in 1..len {
        let val = time_at(i);
        if !(val >= interpolate_time) { continue; }
        let val2 = time_at(i - 1);
        if !(val2 <= interpolate_time) { continue; }
        father = i;
        child = i - 1;
        let num = interpolate_time - time_at(i - 1);
        let time = time_at(i);
        k = num / (time - time_at(i - 1));
        if !k.is_nan() && time_at(i) != time_at(i - 1) { break; }
        k = 1.0;
        break;
    }
    (child, father, k)
}

/// `HitBody` of one player object: the capsule shapes (`CapsuleCollider` of each `NPC_*` Transform) and the history.
#[derive(Clone, Debug)]
pub struct HitBody {
    /// `proxy` and the 11 capsule Transforms (rig node indices), `HitBone` order.
    pub proxy: usize,
    pub nodes: [usize; 11],
    pub capsules: [CapsuleDef; 11],
    /// `ClassArray<HitInfo>(CVars.g_tickrate)`: oldest first.
    infos: VecDeque<HitInfo>,
    capacity: usize,
}

impl HitBody {
    /// `capacity` = `CVars.g_tickrate` (55).
    pub fn new(proxy: usize, nodes: [usize; 11], capsules: [CapsuleDef; 11], capacity: usize) -> Self {
        Self { proxy, nodes, capsules, infos: VecDeque::with_capacity(capacity), capacity }
    }
    /// `ClassArray.Length`.
    pub fn len(&self) -> usize { self.infos.len() }
    pub fn is_empty(&self) -> bool { self.infos.is_empty() }
    pub fn infos(&self) -> &VecDeque<HitInfo> { &self.infos }
    /// `HitBody.OnPoolDespawn`: `infos.Clear()`.
    pub fn clear(&mut self) { self.infos.clear(); }

    /// `HitBody.GetHitInfoUnit`: `capsule.position`, `capsule.rotation.eulerAngles`.
    fn unit_of(rig: &mut Rig, node: usize) -> HitInfoUnit { HitInfoUnit { pos: rig.position(node), euler: rig.euler_angles(node) } }

    /// the 11 capsules' current `position` / `rotation.eulerAngles` (the oracle's state.jsonl `hit`), not stored
    pub fn live_units(&self, rig: &mut Rig) -> [HitInfoUnit; 11] { HitBone::ALL.map(|b| Self::unit_of(rig, self.nodes[b.index()])) }

    /// `HitBody.Add(time)`: snapshot the proxy and the 11 capsule Transforms (`ClassArray.Add`: the oldest entry goes when full).
    pub fn add(&mut self, rig: &mut Rig, time: f32) {
        let mut info = HitInfo { time, ..Default::default() };
        info.proxy = Self::unit_of(rig, self.proxy);
        for b in HitBone::ALL { info.units[b.index()] = Self::unit_of(rig, self.nodes[b.index()]); }
        if self.infos.len() == self.capacity { self.infos.pop_front(); }
        self.infos.push_back(info);
    }

    /// `HitBody.RaycastAll(ray, time, hits)`: interpolate the history at the lag-compensated `time`, 1 m pre-check of the
    /// proxy against the 1000 m ray, then the capsule cast of every bone; each capsule adds its nearer hit to `hits`.
    pub fn raycast_all(&self, ray: &Ray, time: f32, hits: &mut Vec<RayHit>) {
        if self.infos.is_empty() { return; }
        let (ci, fi, k) = interpolate(self.infos.len(), |i| self.infos[i].time, time);
        let (child, father) = (&self.infos[ci], &self.infos[fi]);
        let point = Vector3::lerp(child.proxy.pos, father.proxy.pos, k);
        if !(distance_point_line(point, ray.origin, ray.origin + ray.direction * 1000.0) > 1.0) {
            for b in HitBone::ALL {
                self.set_hit_info_unit(&father.units[b.index()], &child.units[b.index()], k, b, ray, hits);
            }
        }
    }

    /// `HitBody.SetHitInfoUnit`.
    fn set_hit_info_unit(&self, father: &HitInfoUnit, child: &HitInfoUnit, k: f32, bone: HitBone, ray: &Ray, hits: &mut Vec<RayHit>) {
        let position = Vector3::lerp(child.pos, father.pos, k);
        let rotation = Quaternion::lerp(Quaternion::euler_v(child.euler), Quaternion::euler_v(father.euler), k);
        let array = capsule_cast_all(ray, &self.capsules[bone.index()], position, rotation);
        let h = |c: &crate::capsule::CastHit| RayHit { point: c.point, distance: c.distance, bone };
        if array.len() == 2 {
            if (array[0].point - ray.origin).magnitude() > (array[1].point - ray.origin).magnitude() { hits.push(h(&array[1])); } else { hits.push(h(&array[0])); }
        } else if array.len() == 1 {
            hits.push(h(&array[0]));
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn interpolate_picks_the_bracketing_pair() {
        let t = [0.0f32, 1.0, 2.0, 4.0];
        let (c, f, k) = interpolate(4, |i| t[i], 1.5);
        assert_eq!((c, f), (1, 2));
        assert_eq!(k, 0.5);
        let (c, f, k) = interpolate(4, |i| t[i], 3.0);
        assert_eq!((c, f), (2, 3));
        assert_eq!(k, 0.5);
        // later than every entry: the last one, k = 1
        let (c, f, k) = interpolate(4, |i| t[i], 9.0);
        assert_eq!((c, f, k), (3, 3, 1.0));
        // before the first: the same
        let (c, f, k) = interpolate(4, |i| t[i], -1.0);
        assert_eq!((c, f, k), (3, 3, 1.0));
        // a single entry
        assert_eq!(interpolate(1, |_| 5.0, 5.0), (0, 0, 1.0));
        // equal times: k falls back to 1
        let t2 = [1.0f32, 1.0];
        assert_eq!(interpolate(2, |i| t2[i], 1.0), (0, 1, 1.0));
    }
    #[test]
    fn history_keeps_g_tickrate_entries_and_hits_the_interpolated_capsule() {
        use crate::rig::Rig;
        use cw_math::godot::{GQuat, GVec3};
        // a rig of one node: every bone uses it (a standing capsule at x = 10 at t=0 and x = 12 at t=1)
        let mut rig = Rig::new();
        let n = rig.add("n", None, GVec3::new(0.0, 0.0, 0.0), GQuat::new(0.0, 0.0, 0.0, 1.0), GVec3::new(1.0, 1.0, 1.0));
        let caps = [CapsuleDef { center: Vector3::ZERO, radius: 0.5, height: 2.0, direction: 1 }; 11];
        let mut hb = HitBody::new(n, [n; 11], caps, 3);
        for (i, x) in [10.0f32, 12.0, 14.0, 16.0].iter().enumerate() {
            rig.set_local_position(n, Vector3::new(*x, 0.0, 0.0));
            hb.add(&mut rig, i as f32);
        }
        assert_eq!(hb.len(), 3); // the oldest (t = 0) is gone
        assert_eq!(hb.infos()[0].time, 1.0);
        // at t = 1.5 the capsule is at x = 13; a ray along -x from x = 20 hits it at 19.5 / 18.5 away... per bone; nearer point
        let ray = Ray { origin: Vector3::new(20.0, 0.0, 0.0), direction: Vector3::new(-1.0, 0.0, 0.0) };
        let mut hits = Vec::new();
        hb.raycast_all(&ray, 1.5, &mut hits);
        assert_eq!(hits.len(), 11);
        assert!(hits.iter().all(|h| (h.point.x - 13.5).abs() < 1e-4), "{hits:?}");
        // a ray 2 m beside the proxy fails the 1 m pre-check
        let ray = Ray { origin: Vector3::new(20.0, 0.0, 2.0), direction: Vector3::new(-1.0, 0.0, 0.0) };
        let mut hits = Vec::new();
        hb.raycast_all(&ray, 1.5, &mut hits);
        assert!(hits.is_empty());
    }
}
