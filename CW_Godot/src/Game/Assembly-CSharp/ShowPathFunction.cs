using System.Reflection;

[Obfuscation(Exclude = true)]
public delegate T ShowPathFunction<T>(string name, T t, ref string path);
