namespace HallOfFameNamespace;

internal class HOFDataToStr
{
	private static string[] month = new string[12]
	{
		"Январь", "Февраль", "Март", "Апрель", "Май", "Июнь", "Июль", "Август", "Сентябрь", "Октябрь",
		"Ноябрь", "Декабрь"
	};

	public static string GetData(int m)
	{
		m--;
		if (m < month.Length && m > 0)
		{
			return month[m];
		}
		return string.Empty;
	}

	public static string GetData(int m, int y)
	{
		m--;
		if (m < 0)
		{
			m = m % 12 * -1;
			y -= m / 12;
		}
		if (m > 12)
		{
			m %= 12;
			y += m / 12;
		}
		return month[m] + " " + y;
	}
}
