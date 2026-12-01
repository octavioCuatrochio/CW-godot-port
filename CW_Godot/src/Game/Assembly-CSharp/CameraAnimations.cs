using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/CameraAnimations")]
public class CameraAnimations : SingletoneComponent<CameraAnimations>
{
	public CameraAnimation[] animations;

	private List<PlayingCameraAnimation> playing = new List<PlayingCameraAnimation>();

	public void Initialize(Transform root)
	{
		for (int i = 0; i < animations.Length; i++)
		{
			animations[i].Initialize(root);
		}
		ResetTransform();
	}

	public void ResetTransform()
	{
		for (int i = 0; i < playing.Count; i++)
		{
			playing[i].ResetTransform();
		}
	}

	public void Play(AnimationType type)
	{
		PlayingCameraAnimation playingCameraAnimation = new PlayingCameraAnimation(animations[(int)type]);
		playingCameraAnimation.Start();
		playing.Add(playingCameraAnimation);
	}

	public void CallLateUpdate()
	{
		for (int i = 0; i < playing.Count; i++)
		{
			playing[i].Evalute();
		}
		for (int j = 0; j < playing.Count; j++)
		{
			if (playing[j].Ended)
			{
				playing.RemoveAt(j);
				j = -1;
			}
		}
	}
}
