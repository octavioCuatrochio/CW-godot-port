// Fixed-function lighting as Unity 4.1.5 sets it up on desktop GL (apitrace of the original client's weapon viewer):
//   per light: GL_DIFFUSE = GL_SPECULAR = color * intensity, GL_AMBIENT = 0
//   point/spot: GL_CONSTANT_ATTENUATION 1, GL_QUADRATIC_ATTENUATION 25 / range^2 (traced: 0.25 for range 10), no linear
//   GL_LIGHT_MODEL_AMBIENT = RenderSettings.ambientLight * 0.5 (traced 0.1 for 0.2), GL_LIGHT_MODEL_LOCAL_VIEWER = 1
//   spot: Unity's own emulation (CWClient.exe): spotAtt = saturate((rho - cos(angle/2)) / (cos(angle/4) - cos(angle/2)))
// GL lighting equation (OpenGL 1.x): primary = emission + ambientModel*matAmbient + sum att*spot*max(N.L,0)*Ld*matDiffuse,
//   alpha = matDiffuse.a; specular sum att*spot*(N.H)^shininess*Ls*matSpecular (only where N.L > 0) goes to the secondary
//   color with SEPARATE_SPECULAR_COLOR, else into primary. Colors clamped to [0,1] (GL clamps vertex colors).
// GL supports 8 lights; Unity hands an object at most 8, chosen at the object (range must reach its bounds).

uniform float u_radius = 0.0;   // renderer bounds radius (set by GeneratedShaders): lights whose range misses the object are skipped

// GL_LIGHT_MODEL_AMBIENT (ARB state.lightmodel.ambient): RenderSettings.ambientLight * 0.5 (traced rgb; alpha scaled alike)
#define cw_ambient_ff (cw_ambient * 0.5)

// the lights Unity hands an object (up to 8, chosen at its center: directional first, then intensity * GL attenuation)
int cw_pick_lights(vec3 center, out int chosen[8]) {
	int nch = 0;
	for (int k = 0; k < 8; k++) chosen[k] = -1;
	for (int pick = 0; pick < 8; pick++) {
		float best = -1.0; int bi = -1;
		for (int i = 0; i < cw_light_count; i++) {
			bool used = false;
			for (int k = 0; k < pick; k++) if (chosen[k] == i) used = true;
			if (used) continue;
			vec4 t0 = texelFetch(cw_lights, ivec2(0, i), 0);
			vec4 t1 = texelFetch(cw_lights, ivec2(1, i), 0);
			vec4 t3 = texelFetch(cw_lights, ivec2(3, i), 0);
			if ((floatBitsToInt(t3.x) & (1 << u_layer)) == 0) continue;
			float imp;
			if (t0.w > 0.5 && t0.w < 1.5) imp = 1e6 + dot(t1.rgb, vec3(0.3, 0.59, 0.11));
			else {
				float r2 = 1.0 / max(t1.w, 1e-8);
				float dc = length(t0.xyz - center);
				if (dc > sqrt(r2) + u_radius) continue;
				imp = dot(t1.rgb, vec3(0.3, 0.59, 0.11)) / (1.0 + 25.0 * t1.w * dc * dc);
			}
			if (imp > best) { best = imp; bi = i; }
		}
		if (bi < 0) break;
		chosen[pick] = bi; nch++;
	}
	return nch;
}

// LightMode Vertex programs: unity_LightColor/Position/Atten[i] for the same lights, in Unity eye space (V = Unity view
// matrix): directional (-dir, 0), point/spot (position, 1); atten = (spot cos(a/2) or -1, 1/(cos(a/4)-cos(a/2)) or 1,
// quadratic 25/range^2 as in GL above, range^2). Unused slots: black, atten (-1, 1, 0, 0).
void cw_vertex_lights(vec3 center, mat4 V, out vec4 col[8], out vec4 pos[8], out vec4 att[8]) {
	int chosen[8]; int nch = cw_pick_lights(center, chosen);
	for (int k = 0; k < 8; k++) {
		col[k] = vec4(0.0); pos[k] = vec4(0.0, 0.0, 1.0, 0.0); att[k] = vec4(-1.0, 1.0, 0.0, 0.0);
		if (k >= nch) continue;
		int i = chosen[k];
		vec4 t0 = texelFetch(cw_lights, ivec2(0, i), 0);
		vec4 t1 = texelFetch(cw_lights, ivec2(1, i), 0);
		vec4 t2 = texelFetch(cw_lights, ivec2(2, i), 0);
		col[k] = vec4(t1.rgb, 1.0);
		if (t0.w > 0.5 && t0.w < 1.5) { pos[k] = vec4((V * vec4(-normalize(t2.xyz), 0.0)).xyz, 0.0); continue; }
		pos[k] = vec4((V * vec4(t0.xyz, 1.0)).xyz, 1.0);
		att[k] = vec4(-1.0, 1.0, 25.0 * t1.w, 1.0 / max(t1.w, 1e-8));
		if (t0.w < 0.5) {
			float c2 = cos(radians(t2.w) * 0.5), c4 = cos(radians(t2.w) * 0.25);
			att[k].xy = vec2(c2, 1.0 / max(c4 - c2, 1e-4));
		}
	}
}

void ff_light(vec3 P, vec3 N, vec3 cam, vec3 center, vec4 amb, vec4 dif, vec4 spe, vec4 emi, float shin, bool sepspec,
		out vec4 primary, out vec4 secondary) {
	vec3 color = emi.rgb + cw_ambient.rgb * 0.5 * amb.rgb;
	vec3 spec = vec3(0.0);
	vec3 V = normalize(cam - P);
	int chosen[8]; int nch = cw_pick_lights(center, chosen);
	for (int k = 0; k < nch; k++) {
		int i = chosen[k];
		vec4 t0 = texelFetch(cw_lights, ivec2(0, i), 0);
		vec4 t1 = texelFetch(cw_lights, ivec2(1, i), 0);
		vec4 t2 = texelFetch(cw_lights, ivec2(2, i), 0);
		vec3 L; float att = 1.0;
		if (t0.w > 0.5 && t0.w < 1.5) L = -normalize(t2.xyz);
		else {
			vec3 d = t0.xyz - P; float d2 = dot(d, d);
			L = d * inversesqrt(max(d2, 1e-12));
			att = 1.0 / (1.0 + 25.0 * t1.w * d2);
			if (t0.w < 0.5) {
				float rho = max(dot(-L, normalize(t2.xyz)), 0.0);
				float c2 = cos(radians(t2.w) * 0.5), c4 = cos(radians(t2.w) * 0.25);
				att *= clamp((rho - c2) / max(c4 - c2, 1e-4), 0.0, 1.0);
			}
		}
		float nl = max(dot(N, L), 0.0);
		color += att * nl * t1.rgb * dif.rgb;
		if (nl > 0.0) {
			vec3 H = normalize(L + V);
			spec += att * pow(max(dot(N, H), 0.0), shin) * t1.rgb * spe.rgb;
		}
	}
	primary = vec4(clamp(color, 0.0, 1.0), dif.a);
	secondary = vec4(clamp(spec, 0.0, 1.0), 0.0);
	if (!sepspec) { primary.rgb = clamp(primary.rgb + secondary.rgb, 0.0, 1.0); secondary = vec4(0.0); }
}

// fog with the pass colour: UNITY_OUTPUT_PASSFOG in unity_deferred_common.gdshaderinc (included first)
