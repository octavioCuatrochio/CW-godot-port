using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/CustomLight")]
internal class CustomLight : MonoBehaviour
{
	private float rate;

	public float Rate = 0.5f;

	public float maxIntensivity;

	private GraphicValue lightGNAME = new GraphicValue();

	private Vector2[] list;

	private bool show;

	private void Awake()
	{
		rate = Rate;
		list = new Vector2[2]
		{
			new Vector2(0f, 1f),
			new Vector2(rate, 1f)
		};
		lightGNAME.Init(list);
		maxIntensivity = light.intensity;
	}

	private void FixedUpdate()
	{
		if (lightGNAME.Get() == -2f || rate != Rate)
		{
			rate = Rate;
			list = new Vector2[2]
			{
				new Vector2(0f, show ? 1 : 0),
				new Vector2(rate, show ? 1 : 0)
			};
			lightGNAME.Init(list);
			show = !show;
		}
		light.intensity = lightGNAME.Get() * maxIntensivity;
	}
}
