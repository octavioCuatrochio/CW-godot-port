public struct ButtonState
{
	public bool Hover;

	public bool Clicked;

	public bool Selected;

	public bool normal => !Hover || !Selected;

	public ButtonState(bool h, bool c, bool s)
	{
		Hover = h;
		Clicked = c;
		Selected = s;
	}

	public ButtonState(ButtonState s)
	{
		Hover = s.Hover;
		Clicked = s.Clicked;
		Selected = s.Selected;
	}
}
