// Builds the vendored Recast (zlib licence, see cpp/recastnavigation/License.txt) and the C API over it.
//
// Flags follow Arch Linux's packages (the client's Godot is Arch's `godot-mono 4.7.2`, built against the system
// recastnavigation 1.6.0, which Arch builds with its makepkg CFLAGS: -O2, baseline -march=x86-64, no -ffast-math):
// no -march=native, no FMA contraction (PLAN.md 2.2), -fPIC like the Arch godot build, warnings off like its `-w`.
fn main() {
    let rc = "cpp/recastnavigation/Recast";
    let mut b = cc::Build::new();
    b.cpp(true)
        .std("c++17")
        .opt_level(2)
        .debug(false)
        .pic(true)
        .flag("-ffp-contract=off")
        .flag("-fno-fast-math")
        .flag("-w")
        .include(format!("{rc}/Include"));
    // an inherited CXXFLAGS=-march=native must not leak in (FMA would change Recast's float results)
    if std::env::var("CARGO_CFG_TARGET_ARCH").as_deref() == Ok("x86_64") {
        b.flag("-march=x86-64");
    }
    for f in [
        "Recast", "RecastAlloc", "RecastArea", "RecastAssert", "RecastContour", "RecastFilter", "RecastLayers",
        "RecastMesh", "RecastMeshDetail", "RecastRasterization", "RecastRegion",
    ] {
        b.file(format!("{rc}/Source/{f}.cpp"));
        println!("cargo:rerun-if-changed={rc}/Source/{f}.cpp");
    }
    b.file("cpp/cw_recast.cpp");
    println!("cargo:rerun-if-changed=cpp/cw_recast.cpp");
    println!("cargo:rerun-if-changed=build.rs");
    b.compile("cw_recast");
}
