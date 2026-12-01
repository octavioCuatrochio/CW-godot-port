namespace BannerGUINamespace.BannerQueueNamespace;

public abstract class BannerQueueAbstract : BannerQueue
{
	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}

	public virtual void Clear()
	{
	}

	public virtual void Init(float speed)
	{
	}

	public virtual bool Complete()
	{
		return true;
	}

	public virtual bool Inited()
	{
		return true;
	}
}
