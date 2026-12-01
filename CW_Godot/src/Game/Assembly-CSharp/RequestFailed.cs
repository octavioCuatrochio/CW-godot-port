using System;
using System.Reflection;

[Obfuscation(Exclude = true)]
public delegate void RequestFailed(Exception e, string url = "");
