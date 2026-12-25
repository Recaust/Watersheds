using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Watersheds;

internal static class AssemblyResolver
{
	private static string _modDirectory;

	[ModuleInitializer]
	internal static void Initialize()
	{
		_modDirectory = Path.GetDirectoryName(typeof(AssemblyResolver).Assembly.Location);
		AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
	}

	private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
	{
		AssemblyName assemblyName = new AssemblyName(args.Name);
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		for (int i = 0; i < assemblies.Length; i++)
		{
			if (string.Equals(assemblies[i].GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase))
			{
				return assemblies[i];
			}
		}
		if (_modDirectory != null)
		{
			string text = Path.Combine(_modDirectory, assemblyName.Name + ".dll");
			if (File.Exists(text))
			{
				return Assembly.LoadFrom(text);
			}
		}
		return null;
	}
}
