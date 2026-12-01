using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/ChatGUI")]
internal class ChatGUI : Form
{
	[HideInInspector]
	public bool chatVisible;

	private bool talkAll;

	private List<ChatData> messages = new List<ChatData>();

	private string msg = string.Empty;

	public override Rect Rect => new Rect(13f, 265f, 1024f, 1024f);

	[Obfuscation(Exclude = true)]
	private void ChatMessage(object obj)
	{
		object[] array = (object[])obj;
		ChatInfo info = (ChatInfo)(int)array[0];
		if (!Main.UserInfo.settings.graphics.ShouldSwitchOffChat)
		{
			ChatData chatData = new ChatData();
			chatData.info = info;
			chatData.nick = (string)array[1];
			chatData.msg = (string)array[2];
			ChatData chatData2 = chatData;
			chatData2.a.Once(5f);
			messages.Add(chatData2);
		}
	}

	public override void OnInitialized()
	{
		isGameHandler = true;
		isRendering = true;
		isUpdating = true;
		base.MainInitialize();
	}

	public override void Register()
	{
		EventFactory.Register("ChatMessage", this);
	}

	/// Forms.PreGUI gate (input only while no console/menu, not a guest, chat enabled, enough reputation)
	internal bool InputAllowed => !SingletoneForm<Console>.Instance.Visible && !gui.Visible && Main.UserInfo.userID != IDUtil.GuestID && CVars.g_chatEnabled && Main.UserInfo.repa >= CVars.g_chatRepaRequired;

	/// PreGUI: drops the first expired message (once per GUI event)
	internal void Prune()
	{
		if (!InputAllowed)
		{
			return;
		}
		for (int i = 0; i < messages.Count; i++)
		{
			if (!messages[i].a.Visible)
			{
				messages.RemoveAt(i);
				break;
			}
		}
	}

	/// PreGUI's key handling for one KeyDown event (gui.GetKeyDown); true when it opened/closed the chat
	internal bool KeyDown(KeyCode key)
	{
		if (!InputAllowed)
		{
			return false;
		}
		Prune();
		bool shouldSwitchOffChat = Main.UserInfo.settings.graphics.ShouldSwitchOffChat;
		if (chatVisible)
		{
			if (key == KeyCode.Return)
			{
				if (msg != string.Empty)
				{
					Peer.ClientGame.LocalPlayer.Chat(msg, (!talkAll) ? ChatInfo.teammate_message : ChatInfo.enemy_message);
				}
				Hide();
				chatVisible = false;
				msg = string.Empty;
				return true;
			}
		}
		else if (!shouldSwitchOffChat)
		{
			if (key == Main.Binds.talkAll || key == KeyCode.Return)
			{
				Show(0.5f, 0f);
				chatVisible = true;
				talkAll = true;
				msg = string.Empty;
				return true;
			}
			if (key == Main.Binds.talkTeam || key == KeyCode.Return)
			{
				talkAll = !Main.IsTeamGame;
				Show(0.5f, 0f);
				chatVisible = true;
				msg = string.Empty;
				return true;
			}
		}
		return false;
	}

	// drawn by the native view (ui/ChatGUI.tscn, CW.UI.ChatView)
	internal List<ChatData> Messages => messages;

	internal bool TalkAll => talkAll;

	internal string Msg
	{
		get
		{
			return msg;
		}
		set
		{
			msg = value;
		}
	}
}
