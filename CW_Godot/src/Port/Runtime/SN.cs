using System.Collections.Generic;
using G = Godot;

namespace CW.Port
{
	/// perf: interned Godot StringNames. A C# string passed where Godot takes a StringName allocates a new native
	/// StringName per call (freed later by the .NET finalizer thread); per-frame UI/material calls go through this cache.
	internal static class SN
	{
		static readonly Dictionary<string, G.StringName> s_Names = new();
		internal static G.StringName Of(string s)
		{
			if (!s_Names.TryGetValue(s, out var n)) s_Names[s] = n = new G.StringName(s);
			return n;
		}
	}
}
