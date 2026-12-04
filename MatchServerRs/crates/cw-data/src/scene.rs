//! Scene JSON -> game objects, transforms, colliders, behaviours.
//! Ported from `CW_Godot/src/Port/Loading/UnityLoader.cs` (`LoadFileInner`, `ReadTransform`, `ComponentType`),
//! `UnityLoader.Components.cs` (`ReadComponent`, `ColliderCommon`), `UnityLoader.References.cs` (`Ref`, `AssetInner`,
//! `BuildAsset` for physic materials and terrain data) and `Loading/Levels.cs` (`LevelLoader`: which scene file, the
//! additive scenes). Only what the server uses is built: no renderers, materials, textures, audio, lights, prefabs.
use crate::jv;
use crate::mesh::{self, MeshData};
use crate::root::{ConvertedRoot, GuidIndex};
use crate::settings::ProjectSettings;
use crate::space;
use crate::terrain::TerrainData;
use crate::xform::{self, Xf};
use cw_math::godot::{GBasis, GQuat, GVec3};
use cw_math::Vector3;
use serde_json::Value;
use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::Arc;

/// `PhysicMaterial` (class 134, `BuildAsset`): `dynamicFriction`, `staticFriction`, `bounciness`, `frictionCombine`, `bounceCombine`.
#[derive(Clone, Debug, PartialEq)]
pub struct PhysicMaterial {
    pub name: String,
    pub dynamic_friction: f32,
    pub static_friction: f32,
    pub bounciness: f32,
    pub friction_combine: i32,
    pub bounce_combine: i32,
}
impl PhysicMaterial {
    /// `new PhysicMaterial(name)` (Engine/Material.cs): dynamicFriction = staticFriction = 0.6f, bounciness 0, combines 0.
    pub fn named(name: &str) -> Self {
        Self { name: name.to_string(), dynamic_friction: 0.6, static_friction: 0.6, bounciness: 0.0, friction_combine: 0, bounce_combine: 0 }
    }
}

/// The collider classes the loader builds (`UnityLoader.s_Builtin`: 64 MeshCollider, 65 BoxCollider, 135 SphereCollider,
/// 136 CapsuleCollider, 143 CharacterController, 154 TerrainCollider). Centers are already in Godot space (`UnitySpace.Point`).
#[derive(Clone, Debug)]
pub enum ColliderKind {
    Box { center: Vector3, size: Vector3 },
    Sphere { center: Vector3, radius: f32 },
    Capsule { center: Vector3, radius: f32, height: f32, direction: i32 },
    /// `mesh` None = `sharedMesh == null` (no shape); Some with no triangles = a `Mesh` object with empty arrays.
    Mesh { convex: bool, mesh: Option<Arc<MeshData>> },
    /// `terrainData == null` = no shape.
    Terrain { data: Option<Arc<TerrainData>> },
    CharacterController { center: Vector3, radius: f32, height: f32, slope_limit: f32, step_offset: f32, skin_width: f32, min_move_distance: f32 },
}
impl ColliderKind {
    pub fn name(&self) -> &'static str {
        match self {
            Self::Box { .. } => "box", Self::Sphere { .. } => "sphere", Self::Capsule { .. } => "capsule", Self::Mesh { .. } => "mesh",
            Self::Terrain { .. } => "terrain", Self::CharacterController { .. } => "character_controller",
        }
    }
}

/// A `Collider` component: `ColliderCommon` (`m_Enabled`, `m_IsTrigger`, `m_Material`) + the kind's fields.
#[derive(Clone, Debug)]
pub struct Collider {
    /// `Collider.enabled`: `I(d, "m_Enabled") != 0` (an absent field reads as 0 = disabled, like the C#).
    pub enabled: bool,
    /// `Collider.isTrigger`.
    pub is_trigger: bool,
    /// `Collider.sharedMaterial`.
    pub material: Option<Arc<PhysicMaterial>>,
    pub kind: ColliderKind,
}

/// `Rigidbody` fields the physics side needs (`ReadComponent` case Rigidbody).
#[derive(Clone, Debug)]
pub struct Rigidbody { pub mass: f32, pub drag: f32, pub angular_drag: f32, pub use_gravity: bool, pub is_kinematic: bool, pub constraints: i32,
    /// `m_CollisionDetection` (0 = Discrete; absent = 0)
    pub collision_detection: i32 }

/// A MonoBehaviour: the script's class name (`guid_index` entry `script`, `namespace`) and its serialized fields as in the JSON.
#[derive(Clone, Debug)]
pub struct Behaviour {
    pub script: String,
    pub namespace: String,
    /// `m_Enabled`: `!has || not number || != 0`.
    pub enabled: bool,
    pub data: Value,
    /// fileID of the component in its scene file.
    pub fid: String,
}

#[derive(Clone, Debug)]
pub enum Component { Collider(Collider), Rigidbody(Rigidbody), Behaviour(Behaviour) }

/// A GameObject with its Transform (Godot-space local TRS and the cached world pose).
#[derive(Clone, Debug)]
pub struct GameObject {
    pub name: String,
    pub layer: i32,
    pub tag: String,
    /// `m_ActiveSelf`.
    pub active_self: bool,
    /// Index into [`World::scenes`].
    pub scene: usize,
    /// fileID of the GameObject in its scene file.
    pub fid: String,
    pub parent: Option<usize>,
    pub children: Vec<usize>,
    /// `g_LocalPosition` = `UnitySpace.Point(m_LocalPosition)`.
    pub local_pos: GVec3,
    /// `g_LocalRotation` = `UnitySpace.Rotation(m_LocalRotation)` (not normalised, like the C#).
    pub local_rot: GQuat,
    /// `g_LocalScale` (unchanged).
    pub local_scale: GVec3,
    pub comps: Vec<Component>,
    /// `Transform.GodotWorld` (`m_CacheWorld`).
    pub world: Xf,
    /// `Transform.GodotRotation` (`m_CacheRot`).
    pub world_rot: GQuat,
}

#[derive(Clone, Debug)]
pub struct LoadedScene { pub name: String, pub path: PathBuf }

/// Everything loaded: all game objects in creation order (= the C# `UnityRuntime.s_Objects` order, which is the order of
/// `FindObjectsOfType`), the scenes they came from and the project settings.
pub struct World {
    pub gos: Vec<GameObject>,
    pub scenes: Vec<LoadedScene>,
    pub settings: ProjectSettings,
    /// (scene index, component fileID) -> owning game object (what `Ref` resolves in-file component references through).
    comp_owner: HashMap<(usize, String), usize>,
}

impl World {
    pub fn new(settings: ProjectSettings) -> Self { Self { gos: Vec::new(), scenes: Vec::new(), settings, comp_owner: HashMap::new() } }

    /// `GameObject.activeInHierarchy`.
    pub fn active_in_hierarchy(&self, go: usize) -> bool {
        let mut t = Some(go);
        while let Some(i) = t { if !self.gos[i].active_self { return false; } t = self.gos[i].parent; }
        true
    }
    /// The path `a/b/c` of a game object (names from the root).
    pub fn path(&self, go: usize) -> String {
        let mut parts = Vec::new();
        let mut t = Some(go);
        while let Some(i) = t { parts.push(self.gos[i].name.as_str()); t = self.gos[i].parent; }
        parts.reverse();
        parts.join("/")
    }
    /// `Transform.lossyScale` (Unity `GetWorldScaleLossy`): the diagonal of `Basis(worldRot)^T * worldBasis`.
    pub fn lossy_scale(&self, go: usize) -> Vector3 {
        let g = &self.gos[go];
        let m = xform::basis_mul(&xform::basis_transposed(&GBasis::from_quat(g.world_rot)), &g.world.basis);
        Vector3::new(m.r0[0], m.r1[1], m.r2[2])
    }
    /// The Godot body pose `PhysicsBridge.SyncTransform` writes: `Basis(GodotRotation.Normalized())` (identity for a
    /// TerrainCollider: Unity terrains ignore rotation/scale) at `GodotPosition`.
    pub fn body_transform(&self, go: usize, terrain: bool) -> Xf {
        let g = &self.gos[go];
        let basis = if terrain { xform::basis_identity() } else { GBasis::from_quat(g.world_rot.normalized()) };
        Xf::new(basis, g.world.origin)
    }
    /// `Transform.position` as the game code sees it (Godot space).
    pub fn position(&self, go: usize) -> Vector3 { let o = self.gos[go].world.origin; Vector3::new(o.x, o.y, o.z) }
    /// `Transform.eulerAngles` of the world rotation.
    pub fn euler_angles(&self, go: usize) -> Vector3 {
        let q = self.gos[go].world_rot;
        cw_math::Quaternion::new(q.x, q.y, q.z, q.w).euler_angles()
    }
    /// The game object that owns the component (or is) `fileID` of a reference `{fileID: n}` read from a scene object of `scene`.
    pub fn ref_go(&self, scene: usize, r: &Value) -> Option<usize> {
        let k = jv::ref_fid(r)?;
        if let Some(&g) = self.comp_owner.get(&(scene, k.clone())) { return Some(g); }
        self.gos.iter().position(|g| g.scene == scene && g.fid == k)
    }
    /// `Transform.UpdateCache` for every game object.
    fn compute_transforms(&mut self) {
        let n = self.gos.len();
        let mut done = vec![false; n];
        for i in 0..n { self.compute_one(i, &mut done); }
    }
    fn compute_one(&mut self, i: usize, done: &mut Vec<bool>) {
        if done[i] { return; }
        // iterative parent chain (parents first)
        let mut chain = vec![i];
        while let Some(p) = self.gos[*chain.last().unwrap()].parent { if done[p] || chain.contains(&p) { break; } chain.push(p); }
        for &c in chain.iter().rev() {
            let (pos, rot, scl, parent) = { let g = &self.gos[c]; (g.local_pos, g.local_rot, g.local_scale, g.parent) };
            let local = Xf::new(xform::basis_mul(&GBasis::from_quat(rot.normalized()), &xform::basis_from_scale(scl)), pos);
            let (w, r) = match parent {
                Some(p) if done[p] || p != c => { let pg = &self.gos[p]; (pg.world.mul(&local), xform::unit(pg.world_rot.mul_q(rot))) }
                _ => (local, xform::unit(rot)),
            };
            let g = &mut self.gos[c];
            g.world = w; g.world_rot = r; done[c] = true;
        }
    }
}

/// The scene loader: converted root + guid index + caches.
pub struct Loader {
    pub root: ConvertedRoot,
    pub index: GuidIndex,
    pub world: World,
    json_cache: HashMap<PathBuf, Arc<Value>>,
    mesh_cache: HashMap<String, Arc<MeshData>>,
    asset_cache: HashMap<String, Option<Asset>>,
    /// meshes referenced but not resolvable (builtin primitives of the Godot project, not in the converted root)
    pub unresolved_meshes: usize,
}

#[derive(Clone)]
enum Asset { Material(Arc<PhysicMaterial>), Terrain(Arc<TerrainData>) }

/// Unity's "unity default resources" guid (`UnityLoader.AssetInner`).
pub const BUILTIN_GUID: &str = "0000000000000000e000000000000000";

fn class_of(o: &Value) -> i32 { o.get("class").map(jv::as_int).unwrap_or(0) }

impl Loader {
    pub fn new(root: ConvertedRoot) -> Result<Self, String> {
        let index = GuidIndex::load(&root)?;
        let settings = ProjectSettings::load(&root)?;
        Ok(Self { root, index, world: World::new(settings), json_cache: HashMap::new(), mesh_cache: HashMap::new(), asset_cache: HashMap::new(), unresolved_meshes: 0 })
    }

    fn json(&mut self, p: &PathBuf) -> Result<Arc<Value>, String> {
        if let Some(v) = self.json_cache.get(p) { return Ok(v.clone()); }
        let txt = std::fs::read_to_string(p).map_err(|e| format!("{}: {e}", p.display()))?;
        let v: Value = serde_json::from_str(&txt).map_err(|e| format!("{}: {e}", p.display()))?;
        let v = Arc::new(v);
        self.json_cache.insert(p.clone(), v.clone());
        Ok(v)
    }

    /// The scenes the dedicated server has loaded when the level is up, in load order (`SplashController.DownloadBuild`
    /// loads "build"; `PrefabFactory.LoadLevel` then loads the map, `server_add` (host) and `<map>_add`, all additive; "add"
    /// is client-only: `!Peer.Dedicated`). A scene that does not exist is skipped (the C# logs "couldn't be loaded").
    pub fn server_scene_list(map: &str) -> Vec<String> {
        vec!["build".into(), map.to_string(), "server_add".into(), format!("{map}_add")]
    }
    /// Load the dedicated server's level (see [`Self::server_scene_list`]).
    pub fn load_server_level(&mut self, map: &str) -> Result<Vec<String>, String> {
        let mut loaded = Vec::new();
        for s in Self::server_scene_list(map) { if self.load_scene(&s)? { loaded.push(s); } }
        self.awake_layers();
        Ok(loaded)
    }

    /// The level scripts' `Awake` that change a GameObject's layer (it runs for active objects once the level is loaded):
    /// `ShadowZone.Awake`: `gameObject.layer = LayerMask.NameToLayer("shadow_zones")`. The colliders (raycasts with
    /// `level_layers`, the navmesh source) see the new layer.
    fn awake_layers(&mut self) {
        let layer = self.world.settings.name_to_layer("shadow_zones");
        let gos: Vec<usize> = (0..self.world.gos.len()).filter(|&i| self.world.active_in_hierarchy(i)
            && self.world.gos[i].comps.iter().any(|c| matches!(c, Component::Behaviour(b) if b.script == "ShadowZone"))).collect();
        for i in gos { self.world.gos[i].layer = layer; }
    }

    /// `LevelLoader` + `UnityLoader.LoadFile(json, asPrefab: false)` for the objects of a scene (additive: objects are appended,
    /// nothing is destroyed). Returns false when the scene file does not exist.
    pub fn load_scene(&mut self, name: &str) -> Result<bool, String> {
        let Some(path) = self.root.scene_path(name) else { return Ok(false) };
        let doc = self.json(&path)?;
        let scene = self.world.scenes.len();
        self.world.scenes.push(LoadedScene { name: name.to_string(), path });
        let objs = doc.get("objects").and_then(|o| o.as_object()).ok_or_else(|| format!("{name}: no objects"))?;

        // 1) GameObjects, in file order
        let mut go_by_fid: HashMap<String, usize> = HashMap::new();
        for (fid, o) in objs {
            if class_of(o) != 1 { continue; }
            let Some(d) = o.get("data") else { continue };
            let go = GameObject {
                name: jv::s(d, "m_Name").unwrap_or("").to_string(),
                layer: d.get("m_Layer").map(jv::as_int).unwrap_or(0),
                tag: self.world.settings.tag_from_json(jv::s(d, "m_TagString")),
                active_self: d.get("m_IsActive").map(|a| jv::as_int(a) != 0).unwrap_or(true),
                scene, fid: fid.clone(), parent: None, children: Vec::new(),
                local_pos: GVec3::new(0.0, 0.0, 0.0), local_rot: GQuat::new(0.0, 0.0, 0.0, 1.0), local_scale: GVec3::new(1.0, 1.0, 1.0),
                comps: Vec::new(),
                world: Xf::new(xform::basis_identity(), GVec3::new(0.0, 0.0, 0.0)), world_rot: GQuat::new(0.0, 0.0, 0.0, 1.0),
            };
            self.world.gos.push(go);
            go_by_fid.insert(fid.clone(), self.world.gos.len() - 1);
        }

        // 2) components in the GameObject's component order; the Transform (class 4) is the GameObject's own
        let mut transforms: Vec<(usize, &Value)> = Vec::new();
        let mut tf_owner: HashMap<String, usize> = HashMap::new();
        for (fid, o) in objs {
            if class_of(o) != 1 { continue; }
            let go = go_by_fid[fid];
            let Some(list) = o.get("data").and_then(|d| d.get("m_Component")).and_then(|c| c.as_array()) else { continue };
            for entry in list {
                let Some((k, v)) = entry.as_object().and_then(|m| m.iter().next()) else { continue };
                let Ok(cls) = k.parse::<i32>() else { continue };
                let cfid = jv::fid_key(v.get("fileID").unwrap_or(&Value::Null));
                let Some(co) = objs.get(&cfid) else { continue };
                let cdata = co.get("data").unwrap_or(&Value::Null);
                if cls == 4 { tf_owner.insert(cfid.clone(), go); transforms.push((go, cdata)); self.world.comp_owner.insert((scene, cfid), go); continue; }
                let comp = self.read_component(cls, cdata, &cfid, objs, scene);
                if let Some(c) = comp { self.world.gos[go].comps.push(c); self.world.comp_owner.insert((scene, cfid), go); }
            }
        }

        // 3) hierarchy + local poses (`ReadTransform`)
        for (go, d) in &transforms {
            let lp = space::point(jv::v3(d.get("m_LocalPosition").unwrap_or(&Value::Null)));
            let lr = space::rotation(jv::q(d.get("m_LocalRotation").unwrap_or(&Value::Null)));
            let ls = jv::v3(d.get("m_LocalScale").unwrap_or(&Value::Null));
            let g = &mut self.world.gos[*go];
            g.local_pos = GVec3::new(lp.x, lp.y, lp.z);
            g.local_rot = GQuat::new(lr.x, lr.y, lr.z, lr.w);
            g.local_scale = GVec3::new(ls.x, ls.y, ls.z);
            g.children.clear();
            if let Some(ch) = d.get("m_Children").and_then(|c| c.as_array()) {
                for c in ch {
                    let k = jv::fid_key(c.get("fileID").unwrap_or(&Value::Null));
                    if let Some(&child) = tf_owner.get(&k) { self.world.gos[child].parent = Some(*go); self.world.gos[*go].children.push(child); }
                }
            }
        }
        self.world.compute_transforms();
        Ok(true)
    }

    /// `ReadComponent` for the classes the server needs.
    fn read_component(&mut self, cls: i32, d: &Value, cfid: &str, objs: &serde_json::Map<String, Value>, scene: usize) -> Option<Component> {
        let en = |k: &str| d.get(k).map(|e| !e.is_number() || jv::as_int(e) != 0).unwrap_or(true);
        match cls {
            114 => {
                // ComponentType(114): the script's index entry names the class
                let guid = d.get("m_Script").and_then(|s| jv::s(s, "guid"));
                let ie = guid.and_then(|g| self.index.entry(g))?;
                let script = jv::s(ie, "script")?.to_string();
                let namespace = jv::s(ie, "namespace").unwrap_or("").to_string();
                Some(Component::Behaviour(Behaviour { script, namespace, enabled: en("m_Enabled"), data: d.clone(), fid: cfid.to_string() }))
            }
            54 => Some(Component::Rigidbody(Rigidbody {
                mass: jv::f(d, "m_Mass"), drag: jv::f(d, "m_Drag"), angular_drag: jv::f(d, "m_AngularDrag"), use_gravity: jv::i(d, "m_UseGravity", 0) != 0, is_kinematic: jv::i(d, "m_IsKinematic", 0) != 0,
                constraints: jv::i(d, "m_Constraints", 0), collision_detection: jv::i(d, "m_CollisionDetection", 0),
            })),
            64 | 65 | 135 | 136 | 143 | 154 => {
                // ColliderCommon
                let enabled = jv::i(d, "m_Enabled", 0) != 0;
                let is_trigger = jv::i(d, "m_IsTrigger", 0) != 0;
                let material = d.get("m_Material").and_then(|m| self.ref_material(m, objs, scene));
                let center = || space::point(jv::v3(d.get("m_Center").unwrap_or(&Value::Null)));
                let kind = match cls {
                    65 => ColliderKind::Box { center: center(), size: jv::v3(d.get("m_Size").unwrap_or(&Value::Null)) },
                    135 => ColliderKind::Sphere { center: center(), radius: jv::f(d, "m_Radius") },
                    136 => ColliderKind::Capsule { center: center(), radius: jv::f(d, "m_Radius"), height: jv::f(d, "m_Height"), direction: jv::i(d, "m_Direction", 0) },
                    64 => ColliderKind::Mesh { convex: jv::i(d, "m_Convex", 0) != 0, mesh: d.get("m_Mesh").and_then(|m| self.ref_mesh(m)) },
                    143 => ColliderKind::CharacterController {
                        center: center(), radius: jv::f(d, "m_Radius"), height: jv::f(d, "m_Height"), slope_limit: jv::f(d, "m_SlopeLimit"),
                        step_offset: jv::f(d, "m_StepOffset"), skin_width: jv::f(d, "m_SkinWidth"), min_move_distance: jv::f(d, "m_MinMoveDistance"),
                    },
                    _ => ColliderKind::Terrain { data: d.get("m_TerrainData").and_then(|t| self.ref_terrain(t, objs, scene)) },
                };
                Some(Component::Collider(Collider { enabled, is_trigger, material, kind }))
            }
            _ => None,
        }
    }

    // ------------------------------------------------------------ references (`UnityLoader.Ref`)

    /// `Ref(r, typeof(Mesh))`: a guid reference to a `mesh` index entry (`SceneVisuals.LoadMesh` of its glb). A mesh whose
    /// glb is not readable is a `Mesh` with empty arrays; an unknown guid is null.
    fn ref_mesh(&mut self, r: &Value) -> Option<Arc<MeshData>> {
        let fid = jv::ref_fid(r)?;
        let guid = jv::s(r, "guid")?; // no guid: in-file embedded mesh -> BuildAsset gives null for a mesh
        // `AssetInner`: Unity's built-in primitives (guid 0000000000000000e000000000000000, fileID 10202 Cube, 10206 Cylinder,
        // 10207 Sphere, 10208 Capsule, 10209 Plane) load `builtin/<name>.glb` from the Godot project's res://assets, which is
        // not part of the converted root: the Mesh object exists (so the collider has a shape) but its arrays are empty.
        if guid == BUILTIN_GUID && matches!(fid.as_str(), "10202" | "10206" | "10207" | "10208" | "10209") {
            self.unresolved_meshes += 1;
            return Some(Arc::new(MeshData::default()));
        }
        let ie = self.index.entry(guid)?.clone();
        if jv::s(&ie, "kind") != Some("mesh") { return None; }
        let glb = jv::s(&ie, "glb")?.to_string(); // LoadMesh(null) -> null
        if let Some(m) = self.mesh_cache.get(&glb) { return Some(m.clone()); }
        let m = if glb.starts_with(crate::root::CONVERTED_SCHEME) {
            mesh::load_glb(&self.root.abs(&glb))
        } else { MeshData::default() };
        if m.vertices.is_empty() { self.unresolved_meshes += 1; }
        let m = Arc::new(m);
        self.mesh_cache.insert(glb, m.clone());
        Some(m)
    }

    fn ref_material(&mut self, r: &Value, objs: &serde_json::Map<String, Value>, scene: usize) -> Option<Arc<PhysicMaterial>> {
        match self.ref_asset(r, objs, scene, 134)? { Asset::Material(m) => Some(m), _ => None }
    }
    fn ref_terrain(&mut self, r: &Value, objs: &serde_json::Map<String, Value>, scene: usize) -> Option<Arc<TerrainData>> {
        match self.ref_asset(r, objs, scene, 156)? { Asset::Terrain(t) => Some(t), _ => None }
    }
    /// `Ref` -> `Asset(guid, fileID)` / `LoadEmbedded` for a class-134 / class-156 object.
    fn ref_asset(&mut self, r: &Value, objs: &serde_json::Map<String, Value>, scene: usize, want: i32) -> Option<Asset> {
        let fid = jv::ref_fid(r)?;
        let guid = jv::s(r, "guid");
        let (key, obj): (String, Value) = match guid {
            None => {
                // in-file object (LoadEmbedded, cached by "<file>#<fid>")
                let key = format!("{}#{}", self.world.scenes[scene].path.display(), fid);
                if let Some(c) = self.asset_cache.get(&key) { return c.clone(); }
                (key, objs.get(&fid)?.clone())
            }
            Some(g) => {
                // Asset(guid, fid): the entry's json file; the fid when present there, else the entry's mainFileID
                let key = format!("{g}:{fid}");
                if let Some(c) = self.asset_cache.get(&key) { return c.clone(); }
                let ie = self.index.entry(g)?.clone();
                let p = GuidIndex::json_path(&self.root, &ie)?;
                let doc = self.json(&p).ok()?;
                let o = doc.get("objects")?.as_object()?;
                let use_fid = if o.contains_key(&fid) { fid.clone() } else { jv::s(&ie, "mainFileID")?.to_string() };
                (key, o.get(&use_fid)?.clone())
            }
        };
        let d = obj.get("data").cloned().unwrap_or(Value::Null);
        let built = match class_of(&obj) {
            134 if want == 134 => Some(Asset::Material(Arc::new(PhysicMaterial {
                name: jv::s(&d, "m_Name").unwrap_or("").to_string(),
                dynamic_friction: jv::f(&d, "dynamicFriction"), static_friction: jv::f(&d, "staticFriction"), bounciness: jv::f(&d, "bounciness"),
                friction_combine: jv::i(&d, "frictionCombine", 0), bounce_combine: jv::i(&d, "bounceCombine", 0),
            }))),
            156 if want == 156 => TerrainData::build(&d).map(|t| Asset::Terrain(Arc::new(t))),
            _ => None,
        };
        self.asset_cache.insert(key, built.clone());
        built
    }
}
