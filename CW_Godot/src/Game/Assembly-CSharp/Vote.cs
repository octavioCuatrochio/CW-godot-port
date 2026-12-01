using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/Vote")]
internal class Vote : DatabaseEvent
{
	public static Float repaToChange;

	public static bool isVoting;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 1);
		int num2 = (int)Crypt.ResolveVariable(args, 0, 2);
		int num3 = (int)Crypt.ResolveVariable(args, -1, 3);
		EventFactory.Call("StartVoting");
		HtmlLayer.Request("?action=vote&pos=" + num3 + "&votefor=" + num.ToString() + "&vote=" + num2.ToString(), OnResponse, OnFail, string.Empty, string.Empty);
		int[] array = new int[Main.UserInfo.voteInfo.Length + 1];
		Main.UserInfo.voteInfo.CopyTo(array, 0);
		array[array.Length - 1] = num;
		Main.UserInfo.voteInfo = array;
		isVoting = true;
	}

	protected override void OnResponse(string text)
	{
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error"));
			return;
		}
		if ((int)dictionary["result"] == 0)
		{
			Console.print((string)dictionary["message"], Color.green);
			Main.UserInfo.votes = (int)dictionary["new_votes"];
			repaToChange.Value = (int)dictionary["new_repa"];
			repaToChange = null;
		}
		else
		{
			OnFail(new Exception("Vote failed: " + (string)dictionary["message"]));
		}
		isVoting = false;
	}

	protected override void OnFail(Exception e)
	{
		isVoting = false;
		EventFactory.Call("ShowPopup", new Popup(WindowsID.VoteError, "Vote failed", "Vote Failed", PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		EventFactory.Call("StopVoting");
		Console.print(e.ToString(), Color.red);
		repaToChange = null;
	}
}
