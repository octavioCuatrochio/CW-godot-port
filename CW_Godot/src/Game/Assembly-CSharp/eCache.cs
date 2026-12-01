using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/CacheFactory")]
internal class eCache : SingletoneComponent<eCache>
{
	private CWInput input = new CWInput();

	private HitInfo hitInfo = new HitInfo();

	private MoveState moveState = new MoveState();

	private PlayerCmd cmd = new PlayerCmd();

	private PredictionState predicted = new PredictionState();

	private InvokerStateKey invokerStateKey = new InvokerStateKey();

	public static CWInput cwInput
	{
		get
		{
			return SingletoneComponent<eCache>.Instance.input;
		}
		set
		{
			SingletoneComponent<eCache>.Instance.input = value;
		}
	}

	public static HitInfo HitInfo
	{
		get
		{
			return SingletoneComponent<eCache>.Instance.hitInfo;
		}
		set
		{
			SingletoneComponent<eCache>.Instance.hitInfo = value;
		}
	}

	public static MoveState MoveState
	{
		get
		{
			return SingletoneComponent<eCache>.Instance.moveState;
		}
		set
		{
			SingletoneComponent<eCache>.Instance.moveState = value;
		}
	}

	public static PlayerCmd PlayerCmd
	{
		get
		{
			return SingletoneComponent<eCache>.Instance.cmd;
		}
		set
		{
			SingletoneComponent<eCache>.Instance.cmd = value;
		}
	}

	public static PredictionState PredictionState
	{
		get
		{
			return SingletoneComponent<eCache>.Instance.predicted;
		}
		set
		{
			SingletoneComponent<eCache>.Instance.predicted = value;
		}
	}

	public static InvokerStateKey InvokerStateKey
	{
		get
		{
			return SingletoneComponent<eCache>.Instance.invokerStateKey;
		}
		set
		{
			SingletoneComponent<eCache>.Instance.invokerStateKey = value;
		}
	}
}
