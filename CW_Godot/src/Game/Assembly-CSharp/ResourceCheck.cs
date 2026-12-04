using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

internal class ResourceCheck : MonoBehaviour
{
	private static List<string> _loadedNames = new List<string>();

	private static int _scriptsCount = 0;

	private float timer;

	public static event Action<string> OnResourceCheckFailure;

	private void Awake()
	{
		timer = (CW.Port.GameTime.realtimeSinceStartup) + 60f;
	}

	public static void Init()
	{
		_loadedNames.Clear();
		if (Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)) is MonoBehaviour[] array)
		{
			_scriptsCount = array.Length;
			MonoBehaviour[] array2 = array;
			foreach (MonoBehaviour monoBehaviour in array2)
			{
				if (!_loadedNames.Contains(Assembly.GetAssembly(monoBehaviour.GetType()).FullName))
				{
					_loadedNames.Add(Assembly.GetAssembly(monoBehaviour.GetType()).FullName);
				}
			}
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			Assembly[] array3 = assemblies;
			foreach (Assembly assembly in array3)
			{
				if (!_loadedNames.Contains(assembly.FullName))
				{
					_loadedNames.Add(assembly.FullName);
				}
			}
		}
		AppDomain.CurrentDomain.AssemblyLoad += OnNewAssemblyLoaded;
		if (CVars.n_httpDebug)
		{
			CW.Port.Log.Info("Found " + _scriptsCount + " scripts and " + _loadedNames.Count + " assemblyes");
		}
	}

	private static void OnNewAssemblyLoaded(object sender, AssemblyLoadEventArgs args)
	{
		if (!_loadedNames.Contains(args.LoadedAssembly.FullName))
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info("Wrong Assebly = " + args.LoadedAssembly.FullName);
			}
			OnResourceCheckFailure("resCheckNewAss");
		}
	}

	public static bool CheckResources()
	{
		bool result = false;
		if (Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)) is MonoBehaviour[] array)
		{
			List<string> list = new List<string>();
			MonoBehaviour[] array2 = array;
			foreach (MonoBehaviour monoBehaviour in array2)
			{
				if (!_loadedNames.Contains(Assembly.GetAssembly(monoBehaviour.GetType()).FullName))
				{
					list.Add(Assembly.GetAssembly(monoBehaviour.GetType()).FullName);
				}
			}
			if (list.Count > 0)
			{
				result = true;
				foreach (string item in list)
				{
					if (CVars.n_httpDebug)
					{
						CW.Port.Log.Info("Wrong Assebly = " + item);
					}
				}
			}
		}
		return result;
	}

	private void Update()
	{
		if (timer < (CW.Port.GameTime.realtimeSinceStartup))
		{
			timer = (CW.Port.GameTime.realtimeSinceStartup) + 60f + (float)CW.Port.Random.Range(0, 15);
			if (CheckResources() && CVars.InjCheck > 0 && CVars.InjCheckCount > 0)
			{
				CVars.InjCheckCount--;
			}
		}
	}
}
