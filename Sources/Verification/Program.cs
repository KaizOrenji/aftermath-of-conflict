using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Meitou.Data.Fcs;

if (args.Length < 2) throw new ArgumentException("Verification <Meitou> package <mod> | verify <base test install> <mod> <new output> <en_GB|fr_FR>");

string runtime = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    string path = Path.Combine(runtime, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
Run(args[1..]);

[MethodImpl(MethodImplOptions.NoInlining)]
static void Run(string[] args)
{
    if (args is ["package", var mod])
    {
        string path = Path.Combine(mod, "Dynamic Battlefields.mod");
        FcsWriter.WriteFile(new FcsFile { Author = "Kenshi Projects", Description = "Dynamic Battlefields", NextId = 1 }, path);
        if (FcsReader.ReadFile(path).Records.Count != 0) throw new InvalidDataException("Invalid package.");
    }
    else if (args is ["verify", var install, var staged, var output, var language])
    {
        Integration.Run(install, staged, output, language);
    }
    else throw new ArgumentException("Invalid verification command.");
}
