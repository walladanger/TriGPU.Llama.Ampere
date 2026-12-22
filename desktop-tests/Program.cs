using AmpereDesktop;
using System.IO;

var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
Directory.CreateDirectory(tempDir);
var dummyExe = Path.Combine(tempDir, "llama-server.exe");
File.WriteAllBytes(dummyExe, [0x4D, 0x5A]);
var dummyModel = Path.Combine(tempDir, "model with spaces.gguf");
File.WriteAllBytes(dummyModel, [0x42]);

try
{
    var config = new Launch(dummyExe, dummyModel, "0,1", 32768, 8080);
    var psi = AmpereDesktop.Engine.Command(config);

    void Check(string flag,string expected) {
        int i = psi.ArgumentList.IndexOf(flag);
        if(i<0 || psi.ArgumentList[i+1]!=expected) throw new Exception(flag);
    }
    Check("-m",dummyModel);
    Check("--port","8080");
    Check("--tensor-split","1,1");
    Check("--host","127.0.0.1");
    if (psi.EnvironmentVariables["CUDA_VISIBLE_DEVICES"] != "0,1") throw new ArgumentException("Invalid GPU mapping");
    if (psi.UseShellExecute) throw new InvalidOperationException("ShellExecute must be false");

    var badConfig = new Launch(dummyExe, dummyModel, "0,0", 32768, 8080);
    try { AmpereDesktop.Engine.Command(badConfig); throw new Exception("Duplicate devices not rejected"); } catch (ArgumentException) { }

    var badPort = new Launch(dummyExe, dummyModel, "0", 32768, 99999);
    try { AmpereDesktop.Engine.Command(badPort); throw new Exception("Invalid port not rejected"); } catch (ArgumentException) { }

    var missingModel = config with { Model=dummyModel+".missing.gguf" };
    try { AmpereDesktop.Engine.Command(missingModel); throw new Exception("Missing GGUF not rejected"); } catch (ArgumentException) { }
}
finally
{
    if (File.Exists(dummyExe)) File.Delete(dummyExe);
    if (File.Exists(dummyModel)) File.Delete(dummyModel);
    if (Directory.Exists(tempDir)) Directory.Delete(tempDir);
}


Console.WriteLine("Launch checks passed");
if (args.Length == 4)
{
    using var engine = new Engine();
    engine.Log += line => Console.WriteLine(line);
    await engine.StartAsync(new Launch(args[0],args[1],args[2],2048,int.Parse(args[3])));
    if (!engine.Running) throw new Exception("Server not ready");
    var reply = await engine.ChatAsync("Respond with the word hello.");
    if (string.IsNullOrWhiteSpace(reply)) throw new Exception("Empty reply");
    Console.WriteLine("REPLY: " + reply[..Math.Min(100,reply.Length)]);
    engine.Stop();
    if (engine.Running) throw new Exception("Server still marked ready");
    Console.WriteLine("Inference checks passed");
}
