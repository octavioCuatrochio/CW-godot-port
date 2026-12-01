using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Audio")]
internal class Audio : SingletoneComponent<Audio>
{
	private AudioListener other;

	private bool paused;

	public static float soundVolume => Main.UserInfo.settings.soundLoudness;

	public static float musicVolume => Main.UserInfo.settings.musicLoudness;

	public static float radioVolume => Main.UserInfo.settings.graphics.radioLoudness;

	public static AudioListener Listener => SingletoneComponent<Audio>.Instance.other;

	public static void Enable()
	{
		SingletoneComponent<Audio>.Instance.paused = false;
		AudioListener.pause = false;
		AudioListener.volume = Main.UserInfo.settings.globalLoudness;
	}

	public static void Disable()
	{
		SingletoneComponent<Audio>.Instance.paused = true;
		AudioListener.pause = true;
		AudioListener.volume = 0f;
	}

	public static void EnableMusic()
	{
		AutoSound[] array = (AutoSound[])Object.FindObjectsOfType(typeof(AutoSound));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].type == SoundType.music)
			{
				array[i].audio.mute = false;
				array[i].audio.Play();
			}
		}
	}

	public static void DisableMusic()
	{
		AutoSound[] array = (AutoSound[])Object.FindObjectsOfType(typeof(AutoSound));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].type == SoundType.music)
			{
				array[i].audio.mute = true;
			}
		}
	}

	public static void Init()
	{
		RefreshLoudness();
	}

	public static void RefreshLoudness()
	{
		AudioListener.volume = Main.UserInfo.settings.globalLoudness;
		AutoSound[] array = (AutoSound[])Object.FindObjectsOfType(typeof(AutoSound));
		foreach (AutoSound autoSound in array)
		{
			if (autoSound.type == SoundType.music)
			{
				autoSound.Volume = Main.UserInfo.settings.musicLoudness;
			}
			else if (autoSound.type == SoundType.radio)
			{
				autoSound.Volume = Main.UserInfo.settings.graphics.radioLoudness;
			}
			else
			{
				autoSound.Volume = Main.UserInfo.settings.soundLoudness;
			}
		}
	}

	public static void ChangeListener(AudioListener l)
	{
		if (SingletoneComponent<Audio>.Instance.other != null)
		{
			SingletoneComponent<Audio>.Instance.other.enabled = false;
		}
		SingletoneComponent<Audio>.Instance.other = l;
		SingletoneComponent<Audio>.Instance.other.enabled = true;
		if (SingletoneComponent<Audio>.Instance.paused)
		{
			AudioListener.pause = true;
			AudioListener.volume = 0f;
		}
		else
		{
			AudioListener.pause = false;
			AudioListener.volume = Main.UserInfo.settings.globalLoudness;
		}
	}

	public static AudioSource Play(AudioClip clip)
	{
		GameObject gameObject = SingletoneForm<PoolManager>.Instance["sound"].Spawn();
		gameObject.transform.position = Vector3.zero;
		gameObject.transform.parent = Main.Trash;
		if (Peer.Dedicated)
		{
			return gameObject.audio;
		}
		gameObject.audio.clip = clip;
		gameObject.audio.volume = soundVolume;
		gameObject.audio.Play();
		gameObject.GetComponent<PoolItem>().AutoDespawn(clip.length * 1.5f);
		return gameObject.audio;
	}

	public static AudioSource Play(Vector3 pos, AudioClip clip, float minDistance = -1f, float maxDistance = -1f)
	{
		GameObject gameObject = SingletoneForm<PoolManager>.Instance["sound"].Spawn();
		gameObject.transform.position = pos;
		gameObject.transform.parent = Main.Trash;
		if (Peer.Dedicated)
		{
			return gameObject.audio;
		}
		gameObject.audio.clip = clip;
		gameObject.audio.volume = soundVolume;
		gameObject.audio.Play();
		if (minDistance != -1f && maxDistance != -1f)
		{
			gameObject.audio.minDistance = minDistance;
			gameObject.audio.maxDistance = maxDistance;
		}
		gameObject.GetComponent<PoolItem>().AutoDespawn(clip.length * 1.5f);
		return gameObject.audio;
	}

	public static void Play(PoolItem poolItem, AudioClip clip, bool forcePlay = false, float minDistance = 10f, float maxDistance = 150f)
	{
		if (Peer.Dedicated || poolItem == null)
		{
			return;
		}
		AutoSound[] componentsInChildren = poolItem.gameObject.GetComponentsInChildren<AutoSound>();
		foreach (AutoSound autoSound in componentsInChildren)
		{
			if (autoSound.audio.clip == clip && !forcePlay)
			{
				return;
			}
		}
		GameObject gameObject = SingletoneForm<PoolManager>.Instance["sound"].Spawn();
		gameObject.transform.parent = poolItem.transform;
		gameObject.transform.localPosition = Vector3.zero;
		gameObject.GetComponent<PoolItem>().autoDespawn = true;
		gameObject.audio.clip = clip;
		gameObject.audio.minDistance = minDistance;
		gameObject.audio.maxDistance = maxDistance;
		gameObject.audio.volume = soundVolume;
		if (gameObject.activeInHierarchy && gameObject.audio.enabled)
		{
			gameObject.audio.Play();
		}
		gameObject.GetComponent<PoolItem>().AutoDespawn((clip != null) ? clip.length : 1f);
	}

	public static void PlayTyped(PoolItem poolItem, SoundType type, AudioClip clip, bool forcePlay = false, float minDistance = 10f, float maxDistance = 150f)
	{
		if (Peer.Dedicated)
		{
			return;
		}
		AutoSound[] componentsInChildren = poolItem.gameObject.GetComponentsInChildren<AutoSound>();
		foreach (AutoSound autoSound in componentsInChildren)
		{
			if (autoSound.audio.clip == clip && !forcePlay)
			{
				return;
			}
		}
		GameObject gameObject = SingletoneForm<PoolManager>.Instance["sound"].Spawn();
		gameObject.transform.parent = poolItem.transform;
		gameObject.transform.localPosition = Vector3.zero;
		poolItem.Childs.Add(gameObject.GetComponent<PoolItem>());
		gameObject.audio.clip = clip;
		gameObject.audio.minDistance = minDistance;
		gameObject.audio.maxDistance = maxDistance;
		gameObject.audio.priority = 0;
		gameObject.audio.volume = soundVolume;
		if (type == SoundType.music)
		{
			gameObject.audio.volume = Main.UserInfo.settings.musicLoudness;
		}
		if (type == SoundType.radio)
		{
			gameObject.audio.volume = Main.UserInfo.settings.graphics.radioLoudness;
		}
		gameObject.audio.Play();
		gameObject.GetComponent<AutoSound>().type = type;
		gameObject.GetComponent<PoolItem>().AutoDespawn(clip.length * 1.5f);
	}
}
