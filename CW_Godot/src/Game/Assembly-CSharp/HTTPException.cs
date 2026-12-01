using System;

internal class HTTPException : Exception
{
	public HTTPException(string message)
		: base(message)
	{
	}
}
