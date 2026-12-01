using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/PassFriendList")]
internal class PassFriendList : DatabaseEvent
{
	public static int CallCount;

	public override void Initialize(params object[] args)
	{
		CallCount++;
		string obj = (string)Crypt.ResolveVariable(args, string.Empty, 0);
		Dictionary<string, object> dict = new Dictionary<string, object>();
		JSON.ReadWrite(dict, "uids", ref obj, isWrite: true);
		string data = ArrayUtility.ToJSON(dict);
		HtmlLayer.SendCompressed("?action=recordfriends&user_id=" + Main.UserInfo.userID.ToString() + "&firsttime=" + ((!LoadProfile.firstRun) ? "0" : "1"), data, OnResponse, OnFail);
	}

	protected override void OnResponse(string text, string url)
	{
		SuccessAction();
	}

	protected override void OnFail(Exception e, string url)
	{
		FailedAction();
	}
}
