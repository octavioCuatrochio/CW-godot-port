using System.Collections.Generic;

internal class eRaycastSorter : IComparer<eRaycastHit>
{
	public int Compare(eRaycastHit a, eRaycastHit b)
	{
		return a.distance.CompareTo(b.distance);
	}
}
