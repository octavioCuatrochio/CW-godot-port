using System;
using CW.Port;

[Serializable]
[RequireComponent(typeof(Camera))]
[AddComponentMenu("Image Effects/Antialiasing (Image based)")]
[ExecuteInEditMode]
public class AntialiasingAsPostEffect : PostEffectsBase
{
	public AAMode Mode;

	public bool showGeneratedNormals;

	public float offsetScale;

	public float blurRadius;

	public bool dlaaSharp;

	public Shader ssaaShader;

	private Material ssaa;

	public Shader dlaaShader;

	private Material dlaa;

	public Shader nfaaShader;

	private Material nfaa;

	public Shader shaderFXAAPreset2;

	private Material materialFXAAPreset2;

	public Shader shaderFXAAPreset3;

	private Material materialFXAAPreset3;

	public Shader shaderFXAAII;

	private Material materialFXAAII;

	public AntialiasingAsPostEffect()
	{
		Mode = AAMode.FXAA2;
		offsetScale = 0.2f;
		blurRadius = 18f;
	}

	public virtual void CreateMaterials()
	{
		materialFXAAPreset2 = CheckShaderAndCreateMaterial(shaderFXAAPreset2, materialFXAAPreset2);
		materialFXAAPreset3 = CheckShaderAndCreateMaterial(shaderFXAAPreset3, materialFXAAPreset3);
		materialFXAAII = CheckShaderAndCreateMaterial(shaderFXAAII, materialFXAAII);
		nfaa = CheckShaderAndCreateMaterial(nfaaShader, nfaa);
		ssaa = CheckShaderAndCreateMaterial(ssaaShader, ssaa);
		dlaa = CheckShaderAndCreateMaterial(dlaaShader, dlaa);
	}

	public override void Start()
	{
		CreateMaterials();
		CheckSupport(needDepth: false);
	}

	public virtual void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		CreateMaterials();
		if (Mode < AAMode.NFAA)
		{
			Material material = null;
			if (Mode == AAMode.FXAA1PresetB)
			{
				material = materialFXAAPreset3;
			}
			else
			{
				material = ((Mode != AAMode.FXAA1PresetA) ? materialFXAAII : materialFXAAPreset2);
			}
			if (Mode == AAMode.FXAA1PresetA)
			{
				source.anisoLevel = 4;
			}
			else
			{
				source.anisoLevel = 0;
			}
			Graphics.Blit(source, destination, material);
			if (Mode == AAMode.FXAA1PresetA)
			{
				source.anisoLevel = 0;
			}
		}
		else if (Mode == AAMode.SSAA)
		{
			Graphics.Blit(source, destination, ssaa);
		}
		else if (Mode == AAMode.DLAA)
		{
			source.anisoLevel = 0;
			RenderTexture temporary = RenderTexture.GetTemporary(source.width, source.height);
			Graphics.Blit(source, temporary, dlaa, 0);
			Graphics.Blit(temporary, destination, dlaa, (!dlaaSharp) ? 1 : 2);
			RenderTexture.ReleaseTemporary(temporary);
		}
		else if (Mode == AAMode.NFAA)
		{
			source.anisoLevel = 0;
			nfaa.SetFloat("_OffsetScale", offsetScale);
			nfaa.SetFloat("_BlurRadius", blurRadius);
			Graphics.Blit(source, destination, nfaa, showGeneratedNormals ? 1 : 0);
		}
		else
		{
			Graphics.Blit(source, destination);
		}
	}

	public override void Main()
	{
	}
}
