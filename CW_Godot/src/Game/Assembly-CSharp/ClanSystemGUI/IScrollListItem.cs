using System;

namespace ClanSystemGUI;

public interface IScrollListItem : IComparable
{
	float Width { get; }

	float Height { get; }

	void DrawAt(float x, float y, int index);
}
