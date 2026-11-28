// Unity 3.x/4.x legacy forward-base, keywords LIGHTMAP_ON / LIGHTMAP_OFF, DIRLIGHTMAP_OFF SHADOWS_OFF: one shader whose switches reproduce
// the compiled ARBfp1.0 programs of the shaders bay7 uses (AssetRipper_Export/OriginalShaders = CW's p0/*, BuiltinShaders =
// Unity built-ins; print one with _tools/shader_variant.py):
//   Diffuse / Lightmapped        c = tex*_Color * lm*8                                  (lm = unity_Lightmap.rgb * .a)
//   Reflective/Bumped Specular   c = tex*_Color * lm*8 + cube(R)*tex.a*_ReflectColor    (bump, cube)
//   p0/Reflective/Specular       f = (1 - normalize(V_world).z)^2                       (as compiled: world z)
//                                c = tex*_Color*(f*_DefVals.y+_DefVals.x) * lm*8 + cube(R)*tex.a*_ReflectColor*(f*_SpecVals.y+_SpecVals.x)
//   p0/Reflective/Bumped Specular  same, f = (1 - dot(normalize(V_tangent), N_tangent))^2  (bump, cube, fresnel)
//   p0/Bumped Specular           c = tex*_Color*(f*_DefVals.y+_DefVals.x) * lm*8        (bump, fresnel, no cube)
//   p0/Detailed Bumped Specular  c = tex*_Color * lm*8   (its lightmapped variant ignores detail/bump)
// Specular highlights don't exist in these variants (single lightmaps have no light direction). R = reflect(I, N_world).
// Unity rendered in gamma space: math on raw texture values, converted to linear at the end (Godot outputs sRGB).
// World space here is the bridge's x-mirrored one: cube lookups mirror x back to Unity's world.

uniform sampler2D main_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 main_tex_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 color = vec4(1.0);
uniform bool use_lightmap = true;
// RenderSettings, raw Unity (gamma) values, kept current by the shim (RenderSettings setters -> global uniforms):
global uniform vec4 cw_ambient;                        // LIGHTMAP_OFF: SH = ambientLight (no light probes, baked-only lights)
global uniform vec4 cw_fog_color;
global uniform vec4 cw_light0_dir;   // realtime directional lights for LIGHTMAP_OFF (Godot world dir towards the light, w = on)
global uniform vec4 cw_light0_col;   // Unity _LightColor0 = color * intensity (gamma)
global uniform vec4 cw_light1_dir;
global uniform vec4 cw_light1_col;
global uniform vec4 cw_fog_params;                     // x = mode (0 off, 1 linear, 2 exp, 3 exp2), y = density, z = start, w = end
uniform sampler2D lightmap : hint_default_black, filter_linear, repeat_disable;
uniform vec4 lightmap_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform bool lightmap_from_uv1 = false;              // mesh has no UV2: Unity uses the first UV set for the lightmap
uniform bool use_bump = false;
uniform sampler2D bump_map : hint_default_white, filter_linear_mipmap, repeat_enable;   // exported as standard RGB normal map
uniform vec4 bump_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform bool use_cube = false;
uniform samplerCube cube : filter_linear;
uniform vec4 reflect_color = vec4(1.0, 1.0, 1.0, 0.5);
uniform bool use_fresnel = false;                       // CW p0 shaders: _SpecVals / _DefVals
uniform vec4 spec_vals = vec4(1.1, 2.0, 0.0, 0.0);
uniform vec4 def_vals = vec4(0.5, 0.7, 0.0, 0.0);
// Specular of the LIGHTMAP_OFF programs (compiled Normal-BumpSpec / p0 *Specular ARBfp, see PROGRESS):
//   built-in: spec = tex.a * pow(max(0,N.H), 128*_Shininess);  p0: * _SpecPower and exponent * _SpecPower
uniform bool use_specular = false;
uniform bool use_spec_power = false;                    // material has _SpecPower (the CW p0 variants)
uniform vec4 spec_color = vec4(0.5, 0.5, 0.5, 1.0);
uniform float shininess = 0.078125;
uniform float spec_power = 1.0;
uniform int u_layer = 0;                                // renderer's Unity layer (ForwardAdd light culling masks)
// ForwardAdd (PLAN §B1): Unity's per-pixel add passes draw each further pixel light with
//   color*intensity*2 * max(0,N.L) * atten, atten = _LightTextureB0 (point/spot) * spot cookie;
// the shim's light table (LightBridge) is the same data the deferred light pre-pass uses.
global uniform sampler2D cw_lights : filter_nearest, repeat_disable;
global uniform int cw_light_count;
global uniform int cw_pixel_light_count;
global uniform sampler2D cw_atten : filter_linear, repeat_disable;
global uniform sampler2D cw_spot_cookie : filter_linear, repeat_disable;
uniform bool fake_player_clip = false;   // CW p0 "...Mask" shaders: SLT/KIL on _IsFakePlayer < 0 -> every pixel discarded
uniform bool alpha_test = false;
uniform float cutoff = 0.5;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// Unity's framebuffer value is the gamma-space result. Forward+/Mobile encode shader output to sRGB (-> convert to
// linear first); the Compatibility renderer writes it unencoded (OUTPUT_IS_SRGB) -> output the gamma value directly.
vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
vec3 unity_out(vec3 c, bool output_is_srgb) { return output_is_srgb ? clamp(c, 0.0, 1.0) : to_linear(c); }

// AssetRipper glTF: V flipped (v_gltf = 1 - v_unity), PNGs top-down -> apply Unity _ST in Unity UV space
vec2 unity_st(vec2 uv_gltf, vec4 st) {
	vec2 u = vec2(uv_gltf.x, 1.0 - uv_gltf.y);
	u = u * st.xy + st.zw;
	return vec2(u.x, 1.0 - u.y);
}

vec3 n_view_for_light(vec3 n, vec3 t, vec3 b, vec2 uv) {
	if (!use_bump) return n;
	vec2 xy = texture(bump_map, unity_st(uv, bump_st)).rg * 2.0 - 1.0;
	vec3 nt = vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
	return normalize(t * nt.x + b * nt.y + n * nt.z);
}

void fragment() {
	if (fake_player_clip) discard;   // anti-cheat fake players: invisible to the normal renderer
	vec4 tex = texture(main_tex, unity_st(UV, main_tex_st));
	mat3 to_world = mat3(INV_VIEW_MATRIX);
	vec3 n_view = NORMAL;
	vec3 v_view = normalize(VIEW);                       // fragment -> camera
	float f;
	if (use_bump) {
		// UnpackNormal: xy*2-1, z = sqrt(1 - x^2 - y^2)
		vec2 xy = texture(bump_map, unity_st(UV, bump_st)).rg * 2.0 - 1.0;
		vec3 nt = vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
		n_view = normalize(TANGENT * nt.x + BINORMAL * nt.y + NORMAL * nt.z);
		vec3 v_t = normalize(vec3(dot(v_view, TANGENT), dot(v_view, BINORMAL), dot(v_view, NORMAL)));
		f = 1.0 - dot(v_t, nt);
	} else {
		f = 1.0 - normalize(CAMERA_POSITION_WORLD - world_pos).z;
	}
	f = f * f;
	vec3 nw = normalize(to_world * n_view);
	vec3 add_spec = vec3(0.0);
	vec3 light;
	if (use_lightmap) { vec4 lmt = texture(lightmap, unity_st(lightmap_from_uv1 ? UV : UV2, lightmap_st)); light = lmt.rgb * lmt.a * 8.0; }
	else
	{
		// compiled LIGHTMAP_OFF: base*SH + base*_LightColor0*max(0, N.L)*2 per realtime light (Unity 4 forward: Auto lights
		// are baked into lightmapped objects and realtime for everything else)
		light = cw_ambient.rgb;
		if (cw_light0_dir.w > 0.5) light += cw_light0_col.rgb * max(0.0, dot(nw, cw_light0_dir.xyz)) * 2.0;
		if (cw_light1_dir.w > 0.5) light += cw_light1_col.rgb * max(0.0, dot(nw, cw_light1_dir.xyz)) * 2.0;
		// ForwardAdd pixel lights: point/spot lights with Unity's attenuation (and spot cookie). The base pass above already
		// carries the directional lights, so only the non-directional rows are added, up to QualitySettings.pixelLightCount.
		float exponent = (use_spec_power ? spec_power : 1.0) * shininess * 128.0;
		float strength = tex.a * (use_spec_power ? spec_power * (f * spec_vals.y + spec_vals.x) : 1.0);
		vec3 tw = normalize(to_world * TANGENT), bw = normalize(to_world * BINORMAL), nwn = normalize(to_world * NORMAL);
		vec3 vw = normalize(CAMERA_POSITION_WORLD - world_pos);
		int adds = 0;
		for (int i = 0; i < cw_light_count && adds < cw_pixel_light_count; i++) {
			vec4 t0 = texelFetch(cw_lights, ivec2(0, i), 0);
			vec4 t1 = texelFetch(cw_lights, ivec2(1, i), 0);
			vec4 t2 = texelFetch(cw_lights, ivec2(2, i), 0);
			vec4 t3 = texelFetch(cw_lights, ivec2(3, i), 0);
			float type = t0.w;
			if (type > 0.5 && type < 1.5) continue;                 // directional: base pass
			if (type > 2.5) continue;                               // area lights are baked-only
			if (t3.y > 1.5) continue;                               // baked: lightmap only
			int mask = floatBitsToInt(t3.x);
			if ((mask & (1 << u_layer)) == 0) continue;
			vec3 d = world_pos - t0.xyz;
			float d2 = dot(d, d);
			vec3 L = -d * inversesqrt(max(d2, 1e-8));
			float atten = texture(cw_atten, vec2(d2 * t1.w, 0.5)).r;
			if (type < 0.5) {
				// spot: Unity light space (+z forward), perspective(spotAngle) -> [0,1] cookie coords
				vec3 fwd = normalize(t2.xyz);
				vec3 up = abs(fwd.y) < 0.999 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
				vec3 rt = normalize(cross(up, fwd)); vec3 up2 = cross(fwd, rt);
				vec3 ls = vec3(dot(d, rt), dot(d, up2), dot(d, fwd));
				float fn = 1.0 / tan(radians(t2.w) * 0.5);
				float w = -ls.z;
				vec2 cuv = vec2(0.5 * fn * ls.x / w + 0.5, 0.5 * fn * ls.y / w + 0.5);
				atten *= texture(cw_spot_cookie, cuv).r * (w < 0.0 ? 1.0 : 0.0);
			}
			light += t1.rgb * max(0.0, dot(nw, L)) * atten * 2.0;
			if (use_specular && atten > 0.0) {
				vec3 h = normalize(L + vw);
				float s = pow(max(0.0, dot(normalize(vec3(dot(h, tw), dot(h, bw), dot(h, nwn))), vec3(dot(nw, tw), dot(nw, bw), dot(nw, nwn)))), exponent);
				add_spec += spec_color.rgb * t1.rgb * s * strength * atten * 2.0;
			}
			adds++;
		}
	}

	vec3 base = tex.rgb * color.rgb;
	if (use_fresnel) base *= f * def_vals.y + def_vals.x;
	vec3 c = base * light;
	if (use_specular && !use_lightmap)
	{
		c += add_spec;
		// Blinn-Phong highlight of the directional lights: H = normalize(L + V) in tangent space,
		// NdotH^exponent * tex.a [* _SpecPower * fresnel] * _SpecColor * lightColor * 2
		vec3 t = normalize(TANGENT), b = normalize(BINORMAL), n = normalize(NORMAL);
		vec3 v_t = normalize(vec3(dot(v_view, t), dot(v_view, b), dot(v_view, n)));
		float exponent = (use_spec_power ? spec_power : 1.0) * shininess * 128.0;
		float strength = tex.a * (use_spec_power ? spec_power * (f * spec_vals.y + spec_vals.x) : 1.0);
		vec3 n_t = vec3(0.0, 0.0, 1.0);
		if (use_bump) { vec2 xy = texture(bump_map, unity_st(UV, bump_st)).rg * 2.0 - 1.0; n_t = vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy)))); }
		else n_t = vec3(dot(NORMAL, t), dot(NORMAL, b), dot(NORMAL, n));
		if (cw_light0_dir.w > 0.5) {
			vec3 lv = normalize((VIEW_MATRIX * vec4(cw_light0_dir.xyz, 0.0)).xyz);
			vec3 l_t = normalize(vec3(dot(lv, t), dot(lv, b), dot(lv, n)));
			vec3 h = normalize(l_t + v_t);
			c += spec_color.rgb * cw_light0_col.rgb * pow(max(0.0, dot(n_t, h)), exponent) * strength * 2.0;
		}
		if (cw_light1_dir.w > 0.5) {
			vec3 lv = normalize((VIEW_MATRIX * vec4(cw_light1_dir.xyz, 0.0)).xyz);
			vec3 l_t = normalize(vec3(dot(lv, t), dot(lv, b), dot(lv, n)));
			vec3 h = normalize(l_t + v_t);
			c += spec_color.rgb * cw_light1_col.rgb * pow(max(0.0, dot(n_t, h)), exponent) * strength * 2.0;
		}
	}
	if (use_cube) {
		vec3 i_world = normalize(world_pos - CAMERA_POSITION_WORLD);
		vec3 r = reflect(i_world, normalize(to_world * n_view));
		vec3 refl = texture(cube, vec3(-r.x, r.y, r.z)).rgb * tex.a * reflect_color.rgb;
		if (use_fresnel) refl *= f * spec_vals.y + spec_vals.x;
		c += refl;
	}
	if (alpha_test && tex.a * color.a < cutoff) discard;
	// fixed-function fog on eye depth, blended in gamma like Unity: c = mix(fogColor, c, f)
	float z = -VERTEX.z; float fm = cw_fog_params.x; float ff = 1.0;
	if (fm > 2.5) { float e = cw_fog_params.y * z; ff = exp(-e * e); }
	else if (fm > 1.5) ff = exp(-cw_fog_params.y * z);
	else if (fm > 0.5) ff = clamp((cw_fog_params.w - z) / max(cw_fog_params.w - cw_fog_params.z, 1e-4), 0.0, 1.0);
	c = mix(cw_fog_color.rgb, c, clamp(ff, 0.0, 1.0));
	ALBEDO = unity_out(c, OUTPUT_IS_SRGB);
#ifdef UNITY_ALPHA_BLEND
	ALPHA = tex.a * color.a;
#endif
}
