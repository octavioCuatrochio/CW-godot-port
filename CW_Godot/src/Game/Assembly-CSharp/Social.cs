using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class Social : Convertible
{
	public string firstName = string.Empty;

	public string lastName = string.Empty;

	public string photo;

	public string photo_med;

	public string photo_big;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		try
		{
			int i = 0;
			if (firstName.Length > 1)
			{
				try
				{
					for (i = 0; i < firstName.Length; i++)
					{
						char.ConvertToUtf32(firstName, i);
					}
				}
				catch (Exception)
				{
					if (i > 0)
					{
						firstName = firstName.Substring(0, i - 1);
					}
					else
					{
						firstName = string.Empty;
					}
				}
			}
			if (lastName.Length > 1)
			{
				try
				{
					for (i = 0; i < lastName.Length; i++)
					{
						char.ConvertToUtf32(lastName, i);
					}
				}
				catch (Exception)
				{
					if (i > 0)
					{
						lastName = lastName.Substring(0, i - 1);
					}
					else
					{
						lastName = string.Empty;
					}
				}
			}
			JSON.ReadWrite(dict, "first_name", ref firstName, isWrite);
			JSON.ReadWrite(dict, "last_name", ref lastName, isWrite);
			JSON.ReadWrite(dict, "photo", ref photo, isWrite);
			JSON.ReadWrite(dict, "photo_medium", ref photo_med, isWrite);
			JSON.ReadWrite(dict, "photo_big", ref photo_big, isWrite);
			if (photo == "https://vk.com/images/deactivated_cn.png")
			{
				photo = string.Empty;
			}
		}
		catch (Exception)
		{
			CW.Port.Log.Info("Error loading Social Info");
			firstName = string.Empty;
			lastName = string.Empty;
			photo = string.Empty;
			photo_med = string.Empty;
			photo_big = string.Empty;
		}
	}
}
