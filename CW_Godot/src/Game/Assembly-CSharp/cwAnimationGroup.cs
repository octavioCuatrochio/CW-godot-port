using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class cwAnimationGroup
{
	public string name = string.Empty;

	public int layer;

	public WrapMode wrapMode = WrapMode.Once;

	public AnimationBlendMode blendMode;

	public Transform mixingTransform;

	public List<string> animations = new List<string>();
}
