using System;

[Serializable]
internal class ChatData
{
	public ChatInfo info;

	public string nick;

	public string msg;

	public Alpha a = new Alpha();
}
