using System.Collections.Generic;

internal interface Convertible
{
	void Convert(Dictionary<string, object> dict, bool isWrite);
}
