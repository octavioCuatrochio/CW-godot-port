using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CW.Port;
using CW.UI;

namespace Friendster;

internal class FriendsterAPI : MonoBehaviour
{
	private void Start()
	{
		string url = "https://alfa2.contractwarsgame.com/content/index.html?src=canvas&api_domain=www.friendster.com&api_key=7f96cb416716d2263e0ecc5f38a76d25&expires=1409324981&instance_id=1&lang=en&nonce=1409238581.8233156&sandbox=true&session_key=d7713974-7b7e-0d8d-3798-d34bf9fad5c9&country=RU&user_id=206245710&signed_keys=src,api_domain,api_key,expires,instance_id,lang,nonce,sandbox,session_key,country,user_id,signed_keys&sig=cb87116323fbfda1b8bbbf5e82a806a6";
		WallPost wallPost = new WallPost();
		ParseURL(url, wallPost);
		wallPost.label = "sdfsfgsfg";
		wallPost.subject = "sdfgsfg";
		string text = wallPost.Query("http://api.friendster.com/v1/");
		CW.Port.Log.Info(text);
		CW.Port.WebRequest www = new CW.Port.WebRequest(text, new byte[0]);
		CW.Port.Routine.Start(this, Post(www));
	}

	private async CW.Port.Routine Post(CW.Port.WebRequest www)
	{
		await CW.Port.Wait.Frame;
		while (!www.isDone)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		CW.Port.Log.Info(www.text);
	}

	public void ParseURL<T>(string url, T post)
	{
		string[] array = url.Split('?');
		if (array.Length <= 1)
		{
			return;
		}
		string[] array2 = array[1].Split('&');
		string[] array3 = array2;
		foreach (string text in array3)
		{
			string[] array4 = text.Split('=');
			if (array4.Length <= 1)
			{
				continue;
			}
			FieldInfo[] fields = typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public);
			FieldInfo[] array5 = fields;
			foreach (FieldInfo fieldInfo in array5)
			{
				if (!(fieldInfo.Name == array4[0]))
				{
					continue;
				}
				if (fieldInfo.FieldType == typeof(string))
				{
					fieldInfo.SetValue(post, array4[1]);
				}
				if (fieldInfo.FieldType == typeof(int))
				{
					int result = 0;
					if (int.TryParse(array4[1], out result))
					{
						fieldInfo.SetValue(post, result);
					}
				}
				if (fieldInfo.FieldType == typeof(float))
				{
					float result2 = 0f;
					if (float.TryParse(array4[1], out result2))
					{
						fieldInfo.SetValue(post, result2);
					}
				}
			}
		}
	}

	public string CalculateMD5Hash(string input)
	{
		MD5 mD = MD5.Create();
		byte[] bytes = Encoding.ASCII.GetBytes(input);
		byte[] array = mD.ComputeHash(bytes);
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < array.Length; i++)
		{
			stringBuilder.Append(array[i].ToString("X2"));
		}
		return stringBuilder.ToString();
	}
}
