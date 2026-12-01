using System.Collections.Generic;

namespace ClanSystemGUI;

internal class LeadMemberList : ScrollList
{
	private IScrollListItem UpperHeader = new TitleBar(Language.ClansManagmentRequest + " (1)");

	private IScrollListItem LowerHeader = new TitleBar(Language.ClansManagmentCurrent + " (0)");

	protected List<IScrollListItem> requests = new List<IScrollListItem>();

	public void AddRequests(IScrollListItem item)
	{
		if (ItemList.Count < 1)
		{
			requests.Add(item);
			Add(UpperHeader);
			Add(item);
			Add(LowerHeader);
		}
		else
		{
			requests.Add(item);
			ItemList.Insert(1, item);
		}
		RefreshTitles();
	}

	public void RefreshTitles()
	{
		((TitleBar)UpperHeader).SetStr(Language.ClansManagmentRequest + "(" + requests.Count + ")");
		((TitleBar)LowerHeader).SetStr(Language.ClansManagmentCurrent + "(" + (ItemList.Count - requests.Count - ((requests.Count > 0) ? 2 : 0)) + ")");
		DeltaIndex = -((requests.Count > 1) ? (requests.Count + 2) : 0);
	}

	public void MoveToApproved(IScrollListItem item)
	{
		RemoveRquest(item);
		Add(new CurrentInfoBar(this, ((RequestInfoBar)item).RequestInfo));
		RefreshTitles();
	}

	public void RemoveRquest(IScrollListItem item)
	{
		requests.Remove(item);
		Remove(item);
		if (requests.Count == 0)
		{
			scrollPosMin = 0f;
			ScrollPosition.y = 0f;
			Remove(UpperHeader);
			Remove(LowerHeader);
		}
		RefreshTitles();
	}

	public void ClearRequests()
	{
		for (int i = 0; i < requests.Count; i++)
		{
			Remove(requests[i]);
		}
		requests.Clear();
		scrollPosMin = 0f;
		ScrollPosition.y = 0f;
		Remove(UpperHeader);
		Remove(LowerHeader);
	}

	public override void Clear()
	{
		requests.Clear();
		base.Clear();
		RefreshTitles();
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		base.Draw(ui);
	}
}
