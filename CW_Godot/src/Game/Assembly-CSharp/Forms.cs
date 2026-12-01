using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Forms")]
internal class Forms : SingletoneComponent<Forms>
{
	internal MonoEvented[] forms;

	private MainGUI mainGUI;

	private ChatGUI chatGUI;

	private MatchResultGUI matchResultGUI;

	private Console console;

	private SpectactorGUI spectactor;

	private RadioGUI radioGUI;

	private TabGUI tabGUI;

	public static bool keyboardLock
	{
		get
		{
			if (noSpecLock)
			{
				return true;
			}
			if (Main.IsGameLoaded && Main.IsDeadOrSpectactor)
			{
				return true;
			}
			if (Main.IsGameLoaded && Main.IsAlive)
			{
				return false;
			}
			return true;
		}
	}

	public static bool noSpecLock
	{
		get
		{
			if (Main.IsGameLoaded && Main.IsShowingMatchResult)
			{
				return true;
			}
			if (Main.IsGameLoaded && SingletoneComponent<Forms>.Instance.spectactor.teamChoosing)
			{
				return true;
			}
			if (SingletoneComponent<Forms>.Instance.mainGUI.Visible || SingletoneComponent<Forms>.Instance.chatGUI.Visible || SingletoneComponent<Forms>.Instance.matchResultGUI.Visible || SingletoneComponent<Forms>.Instance.console.Visible)
			{
				return true;
			}
			return false;
		}
	}

	public static bool chatLock
	{
		get
		{
			if (SingletoneComponent<Forms>.Instance.chatGUI == null)
			{
				return false;
			}
			return SingletoneComponent<Forms>.Instance.chatGUI.Visible;
		}
	}

	public static bool mouseLock
	{
		get
		{
			if (SingletoneComponent<Forms>.Instance.radioGUI == null || (SingletoneComponent<Forms>.Instance.tabGUI.Visible && SingletoneComponent<Forms>.Instance.tabGUI.IsMouseClicked))
			{
				return false;
			}
			return !SingletoneComponent<Forms>.Instance.radioGUI.Visible;
		}
	}

	public static object Get(Type mono)
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].GetType() == mono)
			{
				return array[i];
			}
		}
		return null;
	}

	[Obfuscation(Exclude = true)]
	private void ShowInterface(object obj)
	{
		EventFactory.Call("HideCreateServer");
		EventFactory.Call("HideSettings");
		EventFactory.Call("HideCarrier");
		EventFactory.Call("HideBankGUI");
		EventFactory.Call("ShowMainGUI");
		EventFactory.Call("HideMainHelpGUI");
		EventFactory.Call("HideHallOfFameGUI");
	}

	[Obfuscation(Exclude = true)]
	private void HideInterface(object obj)
	{
		EventFactory.Call("HideMainGUI");
		EventFactory.Call("HideSearchGames");
		EventFactory.Call("HideCreateServer");
		EventFactory.Call("HideSettings");
		EventFactory.Call("HideCarrier");
		EventFactory.Call("HideBankGUI");
		EventFactory.Call("HideMainHelpGUI");
		EventFactory.Call("HideHallOfFameGUI");
	}

	public static void UpdateForms()
	{
		SingletoneComponent<Forms>.Instance.forms = (MonoEvented[])CW.Port.Object.FindObjectsOfType(typeof(MonoEvented));
		Array.Sort(SingletoneComponent<Forms>.Instance.forms, Form.Compare);
	}

	public static void MainInitialize()
	{
		SingletoneComponent<Forms>.Instance.forms = (MonoEvented[])CW.Port.Object.FindObjectsOfType(typeof(MonoEvented));
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			try
			{
				array[i].MainInitialize();
			}
			catch (Exception e)
			{
				Console.exception(e);
			}
		}
		Array.Sort(SingletoneComponent<Forms>.Instance.forms, Form.Compare);
		Register();
	}

	public static void OnInitialized()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] is SpectactorGUI)
			{
				SingletoneComponent<Forms>.instance.spectactor = (SpectactorGUI)array[i];
			}
			if (array[i] is ChatGUI)
			{
				SingletoneComponent<Forms>.instance.chatGUI = (ChatGUI)array[i];
			}
			if (array[i] is Console)
			{
				SingletoneComponent<Forms>.instance.console = (Console)array[i];
			}
			if (array[i] is MainGUI)
			{
				SingletoneComponent<Forms>.instance.mainGUI = (MainGUI)array[i];
			}
			if (array[i] is MatchResultGUI)
			{
				SingletoneComponent<Forms>.instance.matchResultGUI = (MatchResultGUI)array[i];
			}
			if (array[i] is RadioGUI)
			{
				SingletoneComponent<Forms>.instance.radioGUI = (RadioGUI)array[i];
			}
			if (array[i] is TabGUI)
			{
				SingletoneComponent<Forms>.instance.tabGUI = (TabGUI)array[i];
			}
			array[i].OnInitialized();
		}
	}

	public static void OnConnected()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		Array.Sort(array, Form.Compare);
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnConnected();
		}
	}

	public static void OnDisconnect()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnDisconnect();
		}
	}

	public static void OnLevelLoaded()
	{
		UpdateForms();
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnLevelLoaded();
		}
	}

	public static void OnLevelUnloaded()
	{
		UpdateForms();
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnLevelUnloaded();
		}
	}

	public static void OnQuit()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnQuit();
		}
	}

	public static void Register()
	{
		EventFactory.Register("ShowInterface", SingletoneComponent<Forms>.instance);
		EventFactory.Register("HideInterface", SingletoneComponent<Forms>.instance);
	}

	public static void MasterGUI()
	{
		if ((bool)SingletoneComponent<Forms>.Instance.mainGUI)
		{
			SingletoneComponent<Forms>.instance.mainGUI.WorkWithFocus(SingletoneComponent<Forms>.instance.forms);
		}
		for (int i = 0; i < SingletoneComponent<Forms>.instance.forms.Length; i++)
		{
			if (SingletoneComponent<Forms>.instance.forms[i].isRendering)
			{
				SingletoneComponent<Forms>.instance.forms[i].MasterGUI();
			}
		}
	}

	public static void GameGUI()
	{
		if (!Main.IsGameLoaded)
		{
			return;
		}
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].isRendering)
			{
				array[i].GameGUI();
			}
		}
	}

	public static void PopupInterfaceGUI()
	{
		PopupGUI popupGUI = null;
		for (int i = 0; i < SingletoneComponent<Forms>.instance.forms.Length; i++)
		{
			MonoEvented monoEvented = SingletoneComponent<Forms>.instance.forms[i];
			PopupGUI popupGUI2 = monoEvented as PopupGUI;
			if (!(popupGUI2 == null))
			{
				popupGUI = popupGUI2;
				break;
			}
		}
		if (popupGUI != null)
		{
			popupGUI.InterfaceGUI();
		}
	}

	public static void InterfaceGUI()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].isRendering && (array[i] as Form).Visible)
			{
				array[i].InterfaceGUI();
			}
		}
	}

	public static void PreGUI()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].PreGUI();
		}
	}

	public static void LateGUI()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].isRendering && (array[i] as Form).Visible)
			{
				array[i].LateGUI();
			}
		}
	}

	public static void OnUpdate()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		bool isGameLoaded = Main.IsGameLoaded;
		for (int i = 0; i < array.Length; i++)
		{
			if ((!array[i].isGameHandler || isGameLoaded) && array[i].isUpdating)
			{
				array[i].OnUpdate();
			}
		}
	}

	public static void OnFixedUpdate()
	{
		for (int i = 0; i < SingletoneComponent<Forms>.instance.forms.Length; i++)
		{
			if ((!SingletoneComponent<Forms>.instance.forms[i].isGameHandler || Main.IsGameLoaded) && SingletoneComponent<Forms>.instance.forms[i].isUpdating)
			{
				SingletoneComponent<Forms>.instance.forms[i].OnFixedUpdate();
			}
		}
	}

	public static void OnLateUpdate()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		bool isGameLoaded = Main.IsGameLoaded;
		for (int i = 0; i < array.Length; i++)
		{
			if ((!array[i].isGameHandler || isGameLoaded) && array[i].isUpdating)
			{
				array[i].OnLateUpdate();
			}
		}
	}

	public static void OnSpawn()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnSpawn();
		}
	}

	public static void OnDie()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnDie();
		}
	}

	public static void OnRoundStart()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnRoundStart();
		}
	}

	public static void OnRoundEnd()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnRoundEnd();
		}
	}

	public static void OnMatchStart()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnMatchStart();
		}
	}

	public static void OnMatchEnd()
	{
		MonoEvented[] array = SingletoneComponent<Forms>.instance.forms;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnMatchEnd();
		}
	}
}
