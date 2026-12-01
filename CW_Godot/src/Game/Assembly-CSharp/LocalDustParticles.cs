using CW.Port;
using CW.UI;

[ExecuteInEditMode]
public class LocalDustParticles : MonoBehaviour
{
	public LocalDustParticlesParent PurticlesParent;

	public int Count = 100;

	public Color ParticlesColor = Color.white;

	public float AlphaRandomness;

	public float SizeRandomness;

	public float SideSpeed;

	private Matrix4x4 _lastMatrix;

	private int _lastCount;

	private float _lastSideSpeed;

	private Color _lastParticlesColor;

	private float _lastAlphaRandomness;

	private float _lastSizeRandomness;

	private void OnEnable()
	{
	}
}
