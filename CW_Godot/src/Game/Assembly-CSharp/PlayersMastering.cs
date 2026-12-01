using System.Collections.Generic;

internal class PlayersMastering
{
	private static readonly PlayersMastering _instance = new PlayersMastering();

	public Dictionary<int, PlayerSuits> Players = new Dictionary<int, PlayerSuits>();

	public static PlayersMastering Instance => _instance;
}
