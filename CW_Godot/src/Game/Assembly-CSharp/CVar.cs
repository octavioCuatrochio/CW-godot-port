using System;
using System.Reflection;

[AttributeUsage(AttributeTargets.All)]
[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal class CVar : Attribute
{
	public string default_value = string.Empty;

	public CVarType type;

	public EPermission Permission = EPermission.Moder;

	public string description = string.Empty;

	public string minValue = string.Empty;

	public string maxValue = string.Empty;

	public CVar(string description, string minValue = "", string maxValue = "", CVarType type = CVarType.t_unknown, EPermission permission = EPermission.Moder)
	{
		this.description = description;
		this.minValue = minValue;
		this.maxValue = maxValue;
		this.type = type;
		Permission = permission;
	}

	public CVar(string description, CVarType type)
	{
		this.description = description;
		this.type = type;
	}
}
