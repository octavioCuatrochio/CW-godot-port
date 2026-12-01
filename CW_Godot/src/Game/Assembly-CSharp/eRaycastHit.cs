using CW.Port;
using CW.UI;

public struct eRaycastHit(RaycastHit hit)
{
	public RaycastHit hit = hit;

	public Transform transform = hit.transform;

	public string MaterialName = hit.collider.material.name;

	public float distance = hit.distance;

	public Vector3 point = hit.point;
}
