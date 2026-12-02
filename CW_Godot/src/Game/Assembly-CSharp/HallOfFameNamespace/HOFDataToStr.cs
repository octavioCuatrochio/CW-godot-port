namespace HallOfFameNamespace;

internal class HOFDataToStr
{
	private static string[] month = new string[12]
	{
		"Январь", "Февраль", "Март", "Апрель", "Май", "Июнь", "Июль", "Август", "Сентябрь", "Октябрь",
		"Ноябрь", "Декабрь"
	};

	private static readonly string[] monthEs = new string[12]
	{
		"Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre",
		"Noviembre", "Diciembre"
	};

	private static string[] Months => SpanishText.Active ? monthEs : month;

	public static string GetData(int m)
	{
		m--;
		if (m < month.Length && m > 0)
		{
			return Months[m];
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
		return Months[m] + " " + y;
	}
}
