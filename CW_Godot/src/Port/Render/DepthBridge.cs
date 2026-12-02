using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.Port
{
	/// Unity's _CameraDepthTexture for image effects (Camera.depthTextureMode != None: SunShafts, DoF, GlobalFog...).
	/// Unity 4 renders it with an extra depth-only pass of the camera's opaque objects; here a SubViewport (child of
	/// ImageEffects.Screen, so it renders before the Blit chain) shares the world, a camera posed exactly like the effect
	/// camera, and a full-screen quad on a reserved render layer (RenderLayers.DepthQuadBit, which no Unity camera mask
	/// contains) that reads Godot's depth texture of that pass (opaque objects only, like Unity's) and writes it packed
	/// 24-bit into RGB. With the same near/far, Godot's GL window depth is the value Unity stores.
	/// DepthNormals (SSAO, CustomGlobalFog) gets a second pass that writes Unity's _CameraDepthNormalsTexture encoding,
	/// from the compiled Hidden/Camera-DepthNormalTexture fragment program: RG = n.xy/(1+n.z)*0.28126231+0.5 with n the
	/// view-space normal, BA = EncodeFloatRG(-z_eye / far). The normals are reconstructed from the same depth texture
	/// (derivatives of the view position), because Godot exposes no normal buffer to a shader.
	internal static class DepthBridge
	{
		static G.SubViewport s_Vp; static G.Camera3D s_Cam; static G.MeshInstance3D s_Quad; static G.ShaderMaterial s_Mat;
		static G.SubViewport s_VpN; static G.Camera3D s_CamN; static G.MeshInstance3D s_QuadN; static G.ShaderMaterial s_MatN;
		const string QuadShader = @"shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_test_disabled, depth_draw_never, blend_mix, shadows_disabled;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
void vertex() { POSITION = vec4(VERTEX.xy * 2.0, 0.0, 1.0); }
void fragment() {
	float d = clamp(texture(depth_tex, SCREEN_UV).r, 0.0, 1.0);
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
	d = 1.0 - d;   // Vulkan reverse Z -> GL window depth (same near/far: d_gl = 1 - d_reverse), what _ZBufferParams decodes
#endif
	float v = round(d * 16777215.0);
	vec3 c = vec3(floor(v / 65536.0), mod(floor(v / 256.0), 256.0), mod(v, 256.0)) / 255.0;
	ALBEDO = OUTPUT_IS_SRGB ? c : mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
	ALPHA = 1.0;
}";
		const string NormalsShader = @"shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_test_disabled, depth_draw_never, blend_mix, shadows_disabled;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float far_plane = 1000.0;
void vertex() { POSITION = vec4(VERTEX.xy * 2.0, 0.0, 1.0); }
vec3 view_pos(mat4 inv_proj, vec2 uv, float d) {   // built-ins are only visible in the stage functions: passed in
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec4 c = inv_proj * vec4(uv * 2.0 - 1.0, d * 2.0 - 1.0, 1.0);
#else
	vec4 c = inv_proj * vec4(uv * 2.0 - 1.0, d, 1.0);   // Vulkan NDC depth is the depth-buffer value
#endif
	return c.xyz / c.w;
}
void fragment() {
	float d = clamp(texture(depth_tex, SCREEN_UV).r, 0.0, 1.0);
	vec3 p = view_pos(INV_PROJECTION_MATRIX, SCREEN_UV, d);
	vec3 n = normalize(cross(dFdx(p), dFdy(p)));
	if (n.z < 0.0) n = -n;                     // front faces point towards the camera (+z in view space)
	float lin = clamp(-p.z / far_plane, 0.0, 1.0);
	vec2 enc = fract(vec2(lin, lin * 255.0));
	enc.x -= enc.y * (1.0 / 255.0);            // EncodeFloatRG
	vec3 c = vec3(n.xy / (1.0 + n.z) * 0.28126231 + 0.5, enc.x);
	ALBEDO = OUTPUT_IS_SRGB ? c : mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
	ALPHA = enc.y;
}";

		/// the packed 24-bit camera depth texture (RGB), for image effects that sample _CameraDepthTexture
		internal static G.Texture2D DepthTexture => s_Vp != null && G.GodotObject.IsInstanceValid(s_Vp) ? s_Vp.GetTexture() : null;
		/// _CameraDepthNormalsTexture (RG normal, BA EncodeFloatRG(linear01 depth))
		internal static G.Texture2D DepthNormalsTexture => s_VpN != null && G.GodotObject.IsInstanceValid(s_VpN) ? s_VpN.GetTexture() : null;
		internal static bool Active => s_Vp != null && G.GodotObject.IsInstanceValid(s_Vp) && s_Vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled;

		internal static void Sync(G.Node screen, Camera cam, G.Vector2I size, System.Action<G.Camera3D, Camera> pose)
		{
			bool wantN = cam != null && (cam.depthTextureMode & DepthTextureMode.DepthNormals) != 0;
			if (cam == null || cam.depthTextureMode == DepthTextureMode.None || screen == null)
			{
				if (s_Vp != null && s_Vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled) s_Vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled;
				if (s_VpN != null && s_VpN.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled) s_VpN.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled;
				return;
			}
			if (s_Vp == null || !G.GodotObject.IsInstanceValid(s_Vp))
			{
				s_Vp = new G.SubViewport { Name = "UnityCameraDepth", World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled, TransparentBg = false };
				s_Cam = new G.Camera3D { Name = "DepthCam", Environment = new G.Environment { BackgroundMode = G.Environment.BGMode.Color, BackgroundColor = new G.Color(1, 1, 1, 1) } };
				s_Mat = new G.ShaderMaterial { Shader = new G.Shader { Code = QuadShader } };
				s_Quad = new G.MeshInstance3D { Name = "DepthQuad", Mesh = new G.QuadMesh { Size = new G.Vector2(1, 1) }, Layers = RenderLayers.DepthQuadBit,
					CastShadow = G.GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16384f, MaterialOverride = s_Mat };
				s_Cam.AddChild(s_Quad); s_Quad.Position = new G.Vector3(0, 0, -1f);
				s_Vp.AddChild(s_Cam); screen.AddChild(s_Vp);
				CW.Port.RenderCache.Global("cw_camera_depth", s_Vp.GetTexture());
			}
			if (s_Vp.Size != size) s_Vp.Size = size;
			if (s_Vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Always) s_Vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
			pose(s_Cam, cam);
			if ((s_Cam.CullMask & RenderLayers.DepthQuadBit) == 0) s_Cam.CullMask |= RenderLayers.DepthQuadBit;
			if (!s_Cam.Current) s_Cam.Current = true;
			var qp = new G.Vector3(0, 0, -(s_Cam.Near + s_Cam.Far) * 0.5f);
			if (s_Quad.Position != qp) s_Quad.Position = qp;
			float n = cam.nearClipPlane, f = cam.farClipPlane, x = 1f - f / n, y = f / n;
			CW.Port.RenderCache.Global("cw_zbuffer_params", new G.Vector4(x, y, x / f, y / f));

			if (wantN)
			{
				if (s_VpN == null || !G.GodotObject.IsInstanceValid(s_VpN))
				{
					s_VpN = new G.SubViewport { Name = "UnityCameraDepthNormals", World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled, TransparentBg = false };
					s_CamN = new G.Camera3D { Name = "DepthNormalsCam", Environment = new G.Environment { BackgroundMode = G.Environment.BGMode.Color, BackgroundColor = new G.Color(1, 1, 1, 1) } };
					s_MatN = new G.ShaderMaterial { Shader = new G.Shader { Code = NormalsShader } };
					s_QuadN = new G.MeshInstance3D { Name = "DepthNormalsQuad", Mesh = new G.QuadMesh { Size = new G.Vector2(1, 1) }, Layers = RenderLayers.DepthQuadBit,
						CastShadow = G.GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16384f, MaterialOverride = s_MatN };
					s_CamN.AddChild(s_QuadN); s_QuadN.Position = new G.Vector3(0, 0, -1f);
					s_VpN.AddChild(s_CamN); screen.AddChild(s_VpN);
				}
				if (s_VpN.Size != size) s_VpN.Size = size;
				if (s_VpN.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Always) s_VpN.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
				pose(s_CamN, cam);
				if ((s_CamN.CullMask & RenderLayers.DepthQuadBit) == 0) s_CamN.CullMask |= RenderLayers.DepthQuadBit;
				if (!s_CamN.Current) s_CamN.Current = true;
				var qn = new G.Vector3(0, 0, -(s_CamN.Near + s_CamN.Far) * 0.5f);
				if (s_QuadN.Position != qn) s_QuadN.Position = qn;
				s_MatN.SetShaderParameter(SN.Of("far_plane"), Mathf.Max(f, 1e-4f));
			}
			else if (s_VpN != null && s_VpN.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled) s_VpN.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled;
		}
	}
}
