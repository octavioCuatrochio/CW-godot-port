using CW.Port;
using CW.UI;

internal class TreeShake : MonoBehaviour
{
	public Vector4 Wind = new Vector4(0.08f, 0.03f, 0.05f, 0.2f);

	public float WindFrequency = 0.75f;

	private void Start()
	{
		Shader.SetGlobalColor("_Wind", Wind);
	}

	private void Update()
	{
		Color color = Wind * Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup) * WindFrequency);
		color.a = Wind.w;
		Shader.SetGlobalColor("_Wind", color);
	}
}
