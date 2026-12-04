//! Builds Jolt (cpp/jolt, the commit Godot 4.7.2-stable vendors) plus the Godot jolt_physics module parts
//! (cpp/godot_jolt) and our C API (cpp/cw_jolt.cpp).
//!
//! Flags follow the client's Godot, `4.7.2.stable.mono.arch_linux.ed1daf0bf` (Arch package `godot` 4.7.2-2, PKGBUILD:
//! `scons platform=linuxbsd target=editor production=yes use_llvm=no arch=x86_64 precision=single ...`):
//!  - Godot's `SConstruct`: `-msse4.2 -mpopcnt` (x86_64), `-std=gnu++17`, `-O2` (`optimize=speed_trace`: editor target),
//!    `NDEBUG` (not dev_build); `platform/linuxbsd/detect.py`: `-ffp-contract=off`.
//!  - the PKGBUILD appends `cxxflags="$CXXFLAGS -fPIC ... -march=x86-64 -w"` where Arch's makepkg.conf CXXFLAGS are
//!    `-march=x86-64 -mtune=generic -O2 -pipe -fno-plt -fexceptions -Wp,-D_FORTIFY_SOURCE=3 -Wformat -Werror=format-security
//!    -fstack-clash-protection -fcf-protection -fno-omit-frame-pointer -mno-omit-leaf-frame-pointer -Wp,-D_GLIBCXX_ASSERTIONS`.
//!    Only the codegen-relevant ones are used (no -march=native, no FMA, SSE4.2 + POPCNT but no AVX/F16C/LZCNT, so Jolt
//!    selects JPH_USE_SSE4_1/SSE4_2 like Godot's).
//!  - Godot also links with `production=yes` -> full LTO; strict IEEE float code is unaffected by that.
//! Not reproduced: JPH_DEBUG_RENDERER (editor build only; adds debug-draw arguments, no maths), _GLIBCXX_ASSERTIONS/FORTIFY.
use std::path::{Path, PathBuf};

fn collect(dir: &Path, out: &mut Vec<PathBuf>) {
    let mut entries: Vec<_> = std::fs::read_dir(dir).unwrap().map(|e| e.unwrap().path()).collect();
    entries.sort();
    for p in entries {
        if p.is_dir() {
            collect(&p, out);
        } else if p.extension().map_or(false, |e| e == "cpp") {
            out.push(p);
        }
    }
}

fn main() {
    let root = PathBuf::from(std::env::var("CARGO_MANIFEST_DIR").unwrap()).join("cpp");
    let mut files = Vec::new();
    collect(&root.join("jolt/Jolt"), &mut files); // Godot's SCsub compiles exactly the .cpp files of this tree
    for f in [
        "godot_jolt/misc/jolt_math_funcs.cpp",
        "godot_jolt/shapes/jolt_custom_double_sided_shape.cpp",
        "godot_jolt/shapes/jolt_custom_user_data_shape.cpp",
        "godot_jolt/shapes/jolt_custom_motion_shape.cpp",
        "godot_jolt/spaces/jolt_layers.cpp",
        "cw_jolt.cpp",
    ] {
        files.push(root.join(f));
    }
    let mut b = cc::Build::new();
    b.cpp(true)
        .std("gnu++17")
        .include(root.join("jolt"))
        .include(root.join("compat"))
        .include(root.join("godot_jolt"))
        .include(&root)
        .define("NDEBUG", None)
        .opt_level(2)
        .debug(false)
        .warnings(false)
        .extra_warnings(false)
        .flag("-w")
        .flag("-ffp-contract=off")
        .flag("-march=x86-64")
        .flag("-mtune=generic")
        .flag("-msse4.2")
        .flag("-mpopcnt")
        .flag("-fexceptions")
        .flag("-fno-plt")
        .flag("-fPIC");
    for f in &files {
        b.file(f);
        println!("cargo:rerun-if-changed={}", f.display());
    }
    println!("cargo:rerun-if-changed=build.rs");
    println!("cargo:rerun-if-changed=cpp");
    b.compile("cw_jolt");
}
