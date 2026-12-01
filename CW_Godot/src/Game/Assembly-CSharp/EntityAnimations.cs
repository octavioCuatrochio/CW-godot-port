using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/EntityAnimations")]
public class EntityAnimations : PoolableBehaviour
{
	public enum EntityAnimationPlayType
	{
		Play,
		PlayQueued,
		CrossFade,
		CrossFadeQueued,
		Blend
	}

	public class EntityAnimationState
	{
		[NonSerialized]
		public bool fold = true;

		public AnimationClip clip;

		public AnimationBlendMode blendMode;

		public WrapMode wrapMode = WrapMode.Once;

		public EntityAnimationPlayType playType = EntityAnimationPlayType.CrossFade;

		public int layer;

		public float speed = 1f;

		public float time;

		public EntityAnimationState(AnimationState state)
		{
			clip = state.clip;
			blendMode = state.blendMode;
			wrapMode = state.wrapMode;
			layer = state.layer;
			speed = state.speed;
			time = state.clip.length;
		}

		public void Copy(EntityAnimationState state, bool PT = true, bool BM = true, bool WM = true, bool L = true, bool S = true, bool T = true)
		{
			if (PT)
			{
				playType = state.playType;
			}
			if (BM)
			{
				blendMode = state.blendMode;
			}
			if (WM)
			{
				wrapMode = state.wrapMode;
			}
			if (L)
			{
				layer = state.layer;
			}
			if (S)
			{
				speed = state.speed;
			}
			if (T)
			{
				time = state.time;
			}
		}
	}

	public static EntityAnimations I;

	public List<EntityAnimationState> states = new List<EntityAnimationState>();

	private void OnEnable()
	{
		I = this;
	}

	private void OnDisable()
	{
		I = null;
	}
}
