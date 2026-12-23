[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")] static class DummyApp { static void Main(string[] args) { System.Threading.Thread.Sleep(args.Length == 0 ? 0 : 60000); } }
