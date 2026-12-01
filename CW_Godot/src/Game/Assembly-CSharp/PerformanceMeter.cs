using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

public static class PerformanceMeter
{
	public enum PerfRating
	{
		FPS4,
		FPS16,
		FPS24,
		FPS36,
		FPS60,
		FPS100,
		FPS200
	}

	private static Dictionary<string, string> _lines;

	private static float _nextUpdateTime;

	private static SumArray _fpsSum;

	private static float[] _fpsMin;

	private static float[] _fpsMax;

	public static PerfRating PerformanceRating { get; private set; }

	public static event Action OnFPSChange;

	static PerformanceMeter()
	{
		_lines = new Dictionary<string, string>();
		_nextUpdateTime = float.MinValue;
		_fpsSum = new SumArray(30);
		_fpsMin = new float[7] { -9999f, 7f, 18f, 28f, 40f, 70f, 130f };
		_fpsMax = new float[7] { 12f, 22f, 32f, 50f, 90f, 170f, 999999f };
		OnFPSChange = () =>
		{
		};
		StartData.UpdateForStatic += Update;
		Update();
	}

	private static void AddLog(string n, object t)
	{
		_lines.Add(n, t.ToString());
	}

	public static Dictionary<string, string> GetSystemInfo()
	{
		AddLog("deviceModel", "PC");
		AddLog("deviceType", DeviceType.Desktop);
		AddLog("graphicsDeviceName", Godot.RenderingServer.GetVideoAdapterName());
		AddLog("graphicsDeviceVendor", Godot.RenderingServer.GetVideoAdapterVendor());
		AddLog("graphicsDeviceVersion", Godot.RenderingServer.GetVideoAdapterApiVersion());
		AddLog("graphicsMemorySize", 1024);
		AddLog("graphicsPixelFillrate", -1);
		AddLog("graphicsShaderLevel", 30);
		AddLog("maxTextureSize", 16384);
		AddLog("processorCount", Godot.OS.GetProcessorCount());
		AddLog("processorType", Godot.OS.GetProcessorName());
		AddLog("supportedRenderTargetCount", 8);
		AddLog("supports3DTextures", true);
		AddLog("supportsImageEffects", true);
		AddLog("supportsRenderTextures", true);
		AddLog("supportsShadows", true);
		AddLog("supportsVertexPrograms", true);
		AddLog("systemMemorySize", (int)((long)Godot.OS.GetMemoryInfo()["physical"] / (1024 * 1024)));
		return _lines;
	}

	private static void Update()
	{
		if (CW.Port.GameTime.time < _nextUpdateTime)
		{
			return;
		}
		_nextUpdateTime = CW.Port.GameTime.time + 0.25f;
		_fpsSum.AddValue(1f / CW.Port.GameTime.deltaTime);
		float num = _fpsSum.Sum / (float)_fpsSum.CurrentLength;
		int num2 = (int)PerformanceRating;
		int num3 = num2;
		float num4 = _fpsMin[num2];
		float num5 = _fpsMax[num2];
		if (num < num4)
		{
			num2--;
		}
		else if (num > num5)
		{
			num2++;
		}
		if (num3 != num2)
		{
			if (num2 > 0 && num2 < 7)
			{
				PerformanceRating = (PerfRating)num2;
			}
			OnFPSChange();
		}
	}
}
