using System;

[Serializable]
public class MonoEvented : PoolableBehaviour
{
	public virtual bool isRendering { get; set; }

	public virtual bool isUpdating { get; set; }

	public virtual bool isGameHandler { get; set; }

	public virtual int WindowID { get; set; }

	public virtual void MainInitialize()
	{
		Register();
	}

	public virtual void Clear()
	{
	}

	public virtual void Register()
	{
	}

	public virtual void OnInitialized()
	{
	}

	public virtual void OnQuit()
	{
	}

	public virtual void OnDestroy()
	{
	}

	public virtual void OnEnable()
	{
	}

	public virtual void OnLevelLoaded()
	{
	}

	public virtual void OnConnected()
	{
	}

	public virtual void OnLevelUnloaded()
	{
	}

	public virtual void OnDisconnect()
	{
	}

	public virtual void MasterGUI()
	{
	}

	public virtual void GameGUI()
	{
	}

	public virtual void InterfaceGUI()
	{
	}

	public virtual void PreGUI()
	{
	}

	public virtual void LateGUI()
	{
	}

	public virtual void OnUpdate()
	{
	}

	public virtual void OnFixedUpdate()
	{
	}

	public virtual void OnLateUpdate()
	{
	}

	public virtual void OnSpawn()
	{
	}

	public virtual void OnDie()
	{
	}

	public virtual void OnRoundStart()
	{
	}

	public virtual void OnRoundEnd()
	{
	}

	public virtual void OnMatchStart()
	{
	}

	public virtual void OnMatchEnd()
	{
	}
}
