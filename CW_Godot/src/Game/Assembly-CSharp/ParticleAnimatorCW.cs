using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/ParticleAnimatorCW")]
internal class ParticleAnimatorCW : MonoBehaviour
{
	public AnimationCurve intensivity;

	private Color startColor;

	private GraphicValue time = new GraphicValue();

	private Keyframe[] intensivityKeys;

	public void Awake()
	{
		if (renderer.material.name != "Default-Diffuse (Instance)")
		{
			startColor = renderer.material.GetColor("_TintColor");
		}
		enabled = false;
		intensivityKeys = intensivity.keys;
	}

	private void Enable()
	{
		if (intensivityKeys == null)
		{
			intensivityKeys = intensivity.keys;
		}
	}

	public void Update()
	{
		if (!time.ExistTime())
		{
			time.InitTimer(intensivityKeys[intensivityKeys.Length - 1].time);
		}
		renderer.material.SetColor("_TintColor", startColor * intensivity.Evaluate(time.Get()));
	}
}
