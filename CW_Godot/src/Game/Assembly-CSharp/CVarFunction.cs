using System;
using System.Reflection;

[AttributeUsage(AttributeTargets.All)]
[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal class CVarFunction : Attribute
{
	public CVarType type;

	public EPermission Permission = EPermission.Moder;

	public string description = string.Empty;

	public CVarFunction(string description, CVarType type = CVarType.t_unknown, EPermission permission = EPermission.Moder)
	{
		this.description = description;
		this.type = type;
		Permission = permission;
	}
}
