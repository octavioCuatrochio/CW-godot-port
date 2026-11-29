using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// CW.Port.Display.resolutions: Unity lists the monitor's fullscreen modes, sorted by width (lower first). Godot cannot enumerate
	/// display modes, so they come from the OS like Unity's did: EnumDisplaySettings on Windows, the primary output's XRandR
	/// modes (xrandr) on Linux/X11. Read once; anything else falls back to the current mode.
	internal static class DisplayModes
	{
		static Resolution[] s_Modes;
		internal static Resolution[] Get(Resolution current)
		{
			if (s_Modes != null) return s_Modes;
			var list = new List<Resolution>();
			try
			{
				if (OperatingSystem.IsWindows()) Windows(list);
				else if (OperatingSystem.IsLinux()) Xrandr(list);
			}
			catch (Exception e) { CW.Port.Log.Warning("[screen] display modes: " + e.Message); }
			if (list.Count == 0) list.Add(current);
			s_Modes = list.GroupBy(r => (r.width, r.height, r.refreshRate)).Select(g => g.First())
				.OrderBy(r => r.width).ThenBy(r => r.height).ThenBy(r => r.refreshRate).ToArray();
			return s_Modes;
		}

		static void Xrandr(List<Resolution> list)
		{
			var psi = new System.Diagnostics.ProcessStartInfo("xrandr", "--current") { RedirectStandardOutput = true, UseShellExecute = false };
			using var p = System.Diagnostics.Process.Start(psi);
			if (p == null) return;
			string text = p.StandardOutput.ReadToEnd(); p.WaitForExit(2000);
			bool inPrimary = false, anyPrimary = text.Contains(" connected primary ");
			foreach (var line in text.Split('\n'))
			{
				if (!line.StartsWith(" ")) { inPrimary = line.Contains(" connected ") && (!anyPrimary || line.Contains(" primary ")); continue; }
				if (!inPrimary) continue;
				var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length < 2) continue;
				var wh = parts[0].Split('x');
				if (wh.Length != 2 || !int.TryParse(wh[0], out int w) || !int.TryParse(wh[1].TrimEnd('i'), out int h)) continue;
				foreach (var rate in parts.Skip(1))
					if (float.TryParse(rate.TrimEnd('*', '+'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hz))
						list.Add(new Resolution { width = w, height = h, refreshRate = (int)Math.Round(hz) });
			}
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		struct DEVMODE
		{
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
			public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
			public int dmPositionX, dmPositionY; public int dmDisplayOrientation, dmDisplayFixedOutput;
			public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
			public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
			public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
		}
		[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string deviceName, int modeNum, ref DEVMODE devMode);
		static void Windows(List<Resolution> list)
		{
			var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
			for (int i = 0; EnumDisplaySettingsW(null, i, ref dm); i++)
				list.Add(new Resolution { width = dm.dmPelsWidth, height = dm.dmPelsHeight, refreshRate = dm.dmDisplayFrequency });
		}
	}
}
