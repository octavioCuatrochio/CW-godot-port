using System.Reflection;

[Obfuscation(Exclude = true)]
public enum MatchResultInfo
{
	none = 1,
	FirstPlace = 4,
	LastPlace = 8,
	TeamWin = 0x10,
	TeamLose = 0x20
}
