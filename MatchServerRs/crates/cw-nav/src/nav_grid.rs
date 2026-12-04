//! `CW_Godot/src/Port/Bots/BotNavGrid.cs`: the nearest point on the baked mesh, through a 2D grid of triangles.
//! Pure geometry on the polygons of the baked `NavigationMesh`; port of the C# (single precision, same order).

use crate::bake::NavMeshData;
use crate::math::{v3, Vec3};

pub struct BotNavGrid {
    a: Vec<Vec3>,
    b: Vec<Vec3>,
    c: Vec<Vec3>,
    cells: Vec<Vec<i32>>,
    cell: f32,
    min_x: f32,
    min_z: f32,
    w: i32,
    h: i32,
}

/// `Math.Min(float, float)`.
#[inline]
fn fmin(a: f32, b: f32) -> f32 {
    if a < b { a } else { b }
}
#[inline]
fn fmax(a: f32, b: f32) -> f32 {
    if a > b { a } else { b }
}

impl BotNavGrid {
    /// `BotNavGrid.Triangles`.
    pub fn triangles(&self) -> usize {
        self.a.len()
    }

    /// `BotNavGrid.Build(mesh, cell = 4f)`: polygons as triangle fans; `None` when the mesh has no triangle.
    pub fn build(mesh: &NavMeshData, cell: f32) -> Option<BotNavGrid> {
        let mut tris: Vec<(Vec3, Vec3, Vec3)> = Vec::new();
        for poly in &mesh.polygons {
            let mut k = 1;
            while k + 1 < poly.len() {
                tris.push((
                    mesh.vertices[poly[0] as usize],
                    mesh.vertices[poly[k] as usize],
                    mesh.vertices[poly[k + 1] as usize],
                ));
                k += 1;
            }
        }
        if tris.is_empty() { None } else { Some(Self::new(&tris, cell)) }
    }

    /// The private constructor.
    fn new(tris: &[(Vec3, Vec3, Vec3)], cell: f32) -> BotNavGrid {
        let n = tris.len();
        let mut a = Vec::with_capacity(n);
        let mut b = Vec::with_capacity(n);
        let mut c = Vec::with_capacity(n);
        let (mut min_x, mut min_z, mut max_x, mut max_z) = (f32::MAX, f32::MAX, f32::MIN, f32::MIN);
        for t in tris {
            a.push(t.0);
            b.push(t.1);
            c.push(t.2);
            for v in [t.0, t.1, t.2] {
                min_x = fmin(min_x, v.x);
                max_x = fmax(max_x, v.x);
                min_z = fmin(min_z, v.z);
                max_z = fmax(max_z, v.z);
            }
        }
        let w = std::cmp::max(1, (((max_x - min_x) / cell) as f64).ceil() as i32 + 1);
        let h = std::cmp::max(1, (((max_z - min_z) / cell) as f64).ceil() as i32 + 1);
        let mut g = BotNavGrid { a, b, c, cells: Vec::new(), cell, min_x, min_z, w, h };
        let mut lists: Vec<Vec<i32>> = vec![Vec::new(); (w as usize) * (h as usize)];
        for i in 0..n {
            let x0 = fmin(g.a[i].x, fmin(g.b[i].x, g.c[i].x));
            let x1 = fmax(g.a[i].x, fmax(g.b[i].x, g.c[i].x));
            let z0 = fmin(g.a[i].z, fmin(g.b[i].z, g.c[i].z));
            let z1 = fmax(g.a[i].z, fmax(g.b[i].z, g.c[i].z));
            let (cx0, cx1, cz0, cz1) = (g.cx(x0), g.cx(x1), g.cz(z0), g.cz(z1));
            for cz in cz0..=cz1 {
                for cx in cx0..=cx1 {
                    lists[(cz * w + cx) as usize].push(i as i32);
                }
            }
        }
        g.cells = lists;
        g
    }

    /// `int CX(float x) => Math.Clamp((int)((x - m_MinX) / m_Cell), 0, m_W - 1)`.
    fn cx(&self, x: f32) -> i32 {
        (((x - self.min_x) / self.cell) as i32).clamp(0, self.w - 1)
    }
    fn cz(&self, z: f32) -> i32 {
        (((z - self.min_z) / self.cell) as i32).clamp(0, self.h - 1)
    }

    /// `BotNavGrid.Closest`: the nearest point of the mesh surface to `p`.
    pub fn closest(&self, p: Vec3) -> Vec3 {
        let pcx = (((p.x - self.min_x) / self.cell) as f64).floor() as i32;
        let pcz = (((p.z - self.min_z) / self.cell) as f64).floor() as i32;
        let mut best = f32::MAX;
        let mut best_pt = p;
        let mut any = false;
        let max_ring = std::cmp::max(self.w, self.h) + std::cmp::max(pcx.abs(), pcz.abs()) + 1;
        let visit = |cx: i32, cz: i32, best: &mut f32, best_pt: &mut Vec3, any: &mut bool| {
            if cx < 0 || cx >= self.w || cz < 0 || cz >= self.h {
                return;
            }
            for &i in &self.cells[(cz * self.w + cx) as usize] {
                let i = i as usize;
                let q = closest_on_triangle(p, self.a[i], self.b[i], self.c[i]);
                let d = (q - p).length_squared();
                if d < *best {
                    *best = d;
                    *best_pt = q;
                    *any = true;
                }
            }
        };
        for r in 0..=max_ring {
            // every triangle not yet searched lies in a cell at least (r - 1) cells away in x or z from p's cell
            if any {
                let lower = (r - 1) as f32 * self.cell;
                if lower > 0.0 && lower * lower > best {
                    break;
                }
            }
            // the cells at Chebyshev distance r from p's cell: rows pcz-r and pcz+r in full, the columns between
            for cx in (pcx - r)..=(pcx + r) {
                visit(cx, pcz - r, &mut best, &mut best_pt, &mut any);
                if r > 0 {
                    visit(cx, pcz + r, &mut best, &mut best_pt, &mut any);
                }
            }
            for cz in (pcz - r + 1)..=(pcz + r - 1) {
                visit(pcx - r, cz, &mut best, &mut best_pt, &mut any);
                if r > 0 {
                    visit(pcx + r, cz, &mut best, &mut best_pt, &mut any);
                }
            }
        }
        best_pt
    }
}

/// `BotNavGrid.ClosestOnTriangle`: Ericson, Real-Time Collision Detection 5.1.5.
pub fn closest_on_triangle(p: Vec3, a: Vec3, b: Vec3, c: Vec3) -> Vec3 {
    let ab = b - a;
    let ac = c - a;
    let ap = p - a;
    let d1 = ab.dot(ap);
    let d2 = ac.dot(ap);
    if d1 <= 0.0 && d2 <= 0.0 {
        return a;
    }
    let bp = p - b;
    let d3 = ab.dot(bp);
    let d4 = ac.dot(bp);
    if d3 >= 0.0 && d4 <= d3 {
        return b;
    }
    let vc = d1 * d4 - d3 * d2;
    if vc <= 0.0 && d1 >= 0.0 && d3 <= 0.0 {
        return a + ab * (d1 / (d1 - d3));
    }
    let cp = p - c;
    let d5 = ab.dot(cp);
    let d6 = ac.dot(cp);
    if d6 >= 0.0 && d5 <= d6 {
        return c;
    }
    let vb = d5 * d2 - d1 * d6;
    if vb <= 0.0 && d2 >= 0.0 && d6 <= 0.0 {
        return a + ac * (d2 / (d2 - d6));
    }
    let va = d3 * d6 - d5 * d4;
    if va <= 0.0 && (d4 - d3) >= 0.0 && (d5 - d6) >= 0.0 {
        return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
    }
    let denom = 1.0 / (va + vb + vc);
    let _ = v3;
    a + ab * (vb * denom) + ac * (vc * denom)
}
