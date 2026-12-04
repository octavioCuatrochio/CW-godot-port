using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/Sprite/cwSprite")]
internal class cwSprite : PoolableBehaviour
{
	public Vector3 pos;

	public Texture2D picture;

	public Material material;

	private Mesh mesh;

	private MeshFilter filter;

	private Vector3[] vertices = new Vector3[4];

	private Vector2[] uvs = new Vector2[4];

	private int[] indices = new int[6];

	protected override void Awake()
	{
		mesh = new Mesh();
		mesh.name = "gui_mesh";
		indices[0] = 0;
		indices[1] = 1;
		indices[2] = 2;
		indices[3] = 0;
		indices[4] = 2;
		indices[5] = 3;
		ref Vector2 reference = ref uvs[0];
		reference = new Vector2(0f, 0f);
		ref Vector2 reference2 = ref uvs[1];
		reference2 = new Vector2(0f, 1f);
		ref Vector2 reference3 = ref uvs[2];
		reference3 = new Vector2(1f, 1f);
		ref Vector2 reference4 = ref uvs[3];
		reference4 = new Vector2(1f, 0f);
		mesh.vertices = vertices;
		mesh.triangles = indices;
		mesh.uv = uvs;
		filter = gameObject.AddComponent<MeshFilter>();
		gameObject.AddComponent<MeshRenderer>();
		renderer.material = material;
		renderer.material.mainTexture = picture;
	}

	private void Update()
	{
		if (Camera.mainCamera != null)
		{
			Vector3 vector = pos;
			ref Vector3 reference = ref vertices[0];
			reference = new Vector3(vector.x, vector.z, Camera.mainCamera.nearClipPlane);
			ref Vector3 reference2 = ref vertices[1];
			reference2 = new Vector3(vector.x, vector.z + (float)picture.height, Camera.mainCamera.nearClipPlane);
			ref Vector3 reference3 = ref vertices[2];
			reference3 = new Vector3(vector.x + (float)picture.width, vector.z + (float)picture.height, Camera.mainCamera.nearClipPlane);
			ref Vector3 reference4 = ref vertices[3];
			reference4 = new Vector3(vector.x + (float)picture.width, vector.z, Camera.mainCamera.nearClipPlane);
			for (int i = 0; i < 4; i++)
			{
				ref Vector3 reference5 = ref vertices[i];
				reference5 = Quaternion.Euler(0f, (CW.Port.GameTime.realtimeSinceStartup) * 90f, 0f) * Camera.mainCamera.ScreenToWorldPoint(vertices[i]);
			}
			mesh.vertices = vertices;
			filter.mesh = mesh;
		}
	}
}
