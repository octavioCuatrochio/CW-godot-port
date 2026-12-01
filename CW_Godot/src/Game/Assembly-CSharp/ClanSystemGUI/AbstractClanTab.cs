using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

public abstract class AbstractClanTab : IClanTab
{
	protected Rect rect;

	public virtual void SetRect(Rect rect)
	{
		this.rect = rect;
	}

	public virtual void OnDrawButton()
	{
	}

	public virtual void OnStart()
	{
	}

	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}

	public virtual void OnUpdate()
	{
	}
}
