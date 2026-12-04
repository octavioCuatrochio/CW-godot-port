// C API over Recast for cw-nav: the Recast part of Godot 4.7.2's NavMeshGenerator3D::generator_bake_from_source_geometry_data
// (modules/navigation_3d/3d/nav_mesh_generator_3d.cpp), from rcConfig on to the detail mesh. The rcConfig values are
// computed in Rust (bake.rs), the same way Godot computes them from the NavigationMesh.
#include <Recast.h>

#include <cstdlib>
#include <cstring>

extern "C" {

struct CwRecastConfig {
	float cs, ch;
	int border_size;          // cfg.borderSize
	float walkable_slope_angle;
	int walkable_height, walkable_climb, walkable_radius, max_edge_len;
	float max_simplification_error;
	int min_region_area, merge_region_area, max_verts_per_poly;
	float detail_sample_dist, detail_sample_max_error;
	float bmin[3], bmax[3];
	int partition;            // 0 watershed, 1 monotone, 2 layers (NavigationMesh::SamplePartitionType)
	int filter_low_hanging_obstacles, filter_ledge_spans, filter_walkable_low_height_spans;
};

struct CwRecastObstruction {
	const float *vertices; // xyz triplets
	int nverts;
	float elevation, height;
	int carve;
};

struct CwRecastResult {
	float *verts;            // detail_mesh->verts, nverts * 3
	int nverts;
	unsigned int *meshes;    // detail_mesh->meshes, nmeshes * 4
	int nmeshes;
	unsigned char *tris;     // detail_mesh->tris, ntris * 4
	int ntris;
	int width, height;       // cfg.width / cfg.height
};

// returns 0 ok, otherwise the failing step (1-based, like the ERR_FAIL_COND order in Godot)
int cw_recast_bake(const CwRecastConfig *c, const float *verts, int nverts, const int *tris, int ntris,
		const CwRecastObstruction *obs, int nobs, CwRecastResult *out) {
	rcHeightfield *hf = nullptr;
	rcCompactHeightfield *chf = nullptr;
	rcContourSet *cset = nullptr;
	rcPolyMesh *poly_mesh = nullptr;
	rcPolyMeshDetail *detail_mesh = nullptr;
	rcContext ctx;
	int rc = 0;

	rcConfig cfg;
	memset(&cfg, 0, sizeof(cfg));
	cfg.cs = c->cs;
	cfg.ch = c->ch;
	cfg.borderSize = c->border_size;
	cfg.walkableSlopeAngle = c->walkable_slope_angle;
	cfg.walkableHeight = c->walkable_height;
	cfg.walkableClimb = c->walkable_climb;
	cfg.walkableRadius = c->walkable_radius;
	cfg.maxEdgeLen = c->max_edge_len;
	cfg.maxSimplificationError = c->max_simplification_error;
	cfg.minRegionArea = c->min_region_area;
	cfg.mergeRegionArea = c->merge_region_area;
	cfg.maxVertsPerPoly = c->max_verts_per_poly;
	cfg.detailSampleDist = c->detail_sample_dist;
	cfg.detailSampleMaxError = c->detail_sample_max_error;
	for (int i = 0; i < 3; i++) {
		cfg.bmin[i] = c->bmin[i];
		cfg.bmax[i] = c->bmax[i];
	}

	rcCalcGridSize(cfg.bmin, cfg.bmax, cfg.cs, &cfg.width, &cfg.height);
	out->width = cfg.width;
	out->height = cfg.height;

	hf = rcAllocHeightfield();
	if (!hf) { rc = 1; goto done; }
	if (!rcCreateHeightfield(&ctx, *hf, cfg.width, cfg.height, cfg.bmin, cfg.bmax, cfg.cs, cfg.ch)) { rc = 2; goto done; }

	{
		unsigned char *tri_areas = (unsigned char *)calloc(ntris > 0 ? ntris : 1, 1);
		if (!tri_areas) { rc = 3; goto done; }
		rcMarkWalkableTriangles(&ctx, cfg.walkableSlopeAngle, verts, nverts, tris, ntris, tri_areas);
		bool ok = rcRasterizeTriangles(&ctx, verts, nverts, tris, tri_areas, ntris, *hf, cfg.walkableClimb);
		free(tri_areas);
		if (!ok) { rc = 4; goto done; }
	}

	if (c->filter_low_hanging_obstacles) rcFilterLowHangingWalkableObstacles(&ctx, cfg.walkableClimb, *hf);
	if (c->filter_ledge_spans) rcFilterLedgeSpans(&ctx, cfg.walkableHeight, cfg.walkableClimb, *hf);
	if (c->filter_walkable_low_height_spans) rcFilterWalkableLowHeightSpans(&ctx, cfg.walkableHeight, *hf);

	chf = rcAllocCompactHeightfield();
	if (!chf) { rc = 5; goto done; }
	if (!rcBuildCompactHeightfield(&ctx, cfg.walkableHeight, cfg.walkableClimb, *hf, *chf)) { rc = 6; goto done; }
	rcFreeHeightField(hf);
	hf = nullptr;

	// obstacles that are eroded by the agent radius
	for (int i = 0; i < nobs; i++) {
		if (obs[i].carve) continue;
		if (obs[i].nverts == 0) continue;
		rcMarkConvexPolyArea(&ctx, obs[i].vertices, obs[i].nverts, obs[i].elevation, obs[i].elevation + obs[i].height, RC_NULL_AREA, *chf);
	}

	if (!rcErodeWalkableArea(&ctx, cfg.walkableRadius, *chf)) { rc = 7; goto done; }

	// carving obstacles, applied after the erosion
	for (int i = 0; i < nobs; i++) {
		if (!obs[i].carve) continue;
		if (obs[i].nverts == 0) continue;
		rcMarkConvexPolyArea(&ctx, obs[i].vertices, obs[i].nverts, obs[i].elevation, obs[i].elevation + obs[i].height, RC_NULL_AREA, *chf);
	}

	if (c->partition == 0) {
		if (!rcBuildDistanceField(&ctx, *chf)) { rc = 8; goto done; }
		if (!rcBuildRegions(&ctx, *chf, cfg.borderSize, cfg.minRegionArea, cfg.mergeRegionArea)) { rc = 9; goto done; }
	} else if (c->partition == 1) {
		if (!rcBuildRegionsMonotone(&ctx, *chf, cfg.borderSize, cfg.minRegionArea, cfg.mergeRegionArea)) { rc = 9; goto done; }
	} else {
		if (!rcBuildLayerRegions(&ctx, *chf, cfg.borderSize, cfg.minRegionArea)) { rc = 9; goto done; }
	}

	cset = rcAllocContourSet();
	if (!cset) { rc = 10; goto done; }
	if (!rcBuildContours(&ctx, *chf, cfg.maxSimplificationError, cfg.maxEdgeLen, *cset)) { rc = 11; goto done; }

	poly_mesh = rcAllocPolyMesh();
	if (!poly_mesh) { rc = 12; goto done; }
	if (!rcBuildPolyMesh(&ctx, *cset, cfg.maxVertsPerPoly, *poly_mesh)) { rc = 13; goto done; }

	detail_mesh = rcAllocPolyMeshDetail();
	if (!detail_mesh) { rc = 14; goto done; }
	if (!rcBuildPolyMeshDetail(&ctx, *poly_mesh, *chf, cfg.detailSampleDist, cfg.detailSampleMaxError, *detail_mesh)) { rc = 15; goto done; }

	out->nverts = detail_mesh->nverts;
	out->nmeshes = detail_mesh->nmeshes;
	out->ntris = detail_mesh->ntris;
	out->verts = (float *)malloc(sizeof(float) * 3 * (detail_mesh->nverts > 0 ? detail_mesh->nverts : 1));
	out->meshes = (unsigned int *)malloc(sizeof(unsigned int) * 4 * (detail_mesh->nmeshes > 0 ? detail_mesh->nmeshes : 1));
	out->tris = (unsigned char *)malloc(4 * (detail_mesh->ntris > 0 ? detail_mesh->ntris : 1));
	memcpy(out->verts, detail_mesh->verts, sizeof(float) * 3 * detail_mesh->nverts);
	memcpy(out->meshes, detail_mesh->meshes, sizeof(unsigned int) * 4 * detail_mesh->nmeshes);
	memcpy(out->tris, detail_mesh->tris, 4 * detail_mesh->ntris);

done:
	if (hf) rcFreeHeightField(hf);
	if (chf) rcFreeCompactHeightfield(chf);
	if (cset) rcFreeContourSet(cset);
	if (poly_mesh) rcFreePolyMesh(poly_mesh);
	if (detail_mesh) rcFreePolyMeshDetail(detail_mesh);
	return rc;
}

void cw_recast_free(CwRecastResult *r) {
	free(r->verts);
	free(r->meshes);
	free(r->tris);
	r->verts = nullptr;
	r->meshes = nullptr;
	r->tris = nullptr;
}

} // extern "C"
