using System.Collections;
using CW.Port;
using CW.UI;

public class RaycastSorter : IComparer
{
	public int Compare(object a, object b)
	{
		RaycastHit raycastHit = (RaycastHit)a;
		RaycastHit raycastHit2 = (RaycastHit)b;
		return raycastHit.distance.CompareTo(raycastHit2.distance);
	}
}
