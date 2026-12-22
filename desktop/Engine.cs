using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.IO;
using System.Text.Json;

namespace AmpereDesktop;

public sealed record Launch(string Server, string Model, string Devices, int Context, int Port);

public sealed class Engine : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        { Timeout = TimeSpan.FromMinutes(5) };
    private CancellationTokenSource? lifetime;
    private Process? process;
    private string address = "";
    private readonly string key = Guid.NewGuid().ToString("N");
    public event Action<string>? Log;
    public bool Running => process is { HasExited:false } && ready;
    private bool ready;

    public static ProcessStartInfo Command(Launch config)
    {
        if (!File.Exists(config.Server) || !Path.GetFileName(config.Server).Equals("llama-server.exe",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select a trusted llama-server.exe.");
        if (!File.Exists(config.Model) || !config.Model.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select an existing GGUF.");
        if (config.Port is <1024 or >65535 || config.Context is <512 or >1048576)
            throw new ArgumentException("Use port 1024–65535 and context 512–1048576.");
        var ids = config.Devices.Split(',');
        if (ids.Distinct().Count()!=ids.Length || ids.Any(s=>s.Length==0 || !s.All(char.IsAsciiDigit) || !int.TryParse(s,out var id) || id.ToString()!=s))
            throw new ArgumentException("Use unique GPU numbers separated by commas.");
        var psi = new ProcessStartInfo(Path.GetFullPath(config.Server)) {
            UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true,
            CreateNoWindow=true, WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(config.Server))!
        };
        foreach (var arg in new[]{"--host","127.0.0.1","--port",config.Port.ToString(),"-m",Path.GetFullPath(config.Model),
            "-c",config.Context.ToString(),"-ngl","all","--alias","local","--parallel","1"})
            psi.ArgumentList.Add(arg);
        psi.Environment["CUDA_DEVICE_ORDER"]="PCI_BUS_ID";
        psi.Environment["CUDA_VISIBLE_DEVICES"]=config.Devices;
        if(ids.Length>1) {
            psi.ArgumentList.Add("--tensor-split");
            psi.ArgumentList.Add(string.Join(",",ids.Select(_=>"1")));
        }
        return psi;
    }

    public async Task StartAsync(Launch config)
    {
        if (process is not null) throw new InvalidOperationException("Stop this instance first.");
        var psi=Command(config);
        using (var probe=new TcpListener(IPAddress.Loopback,config.Port)) probe.Start();
        address=$"http://127.0.0.1:{config.Port}";
        psi.Environment["LLAMA_API_KEY"]=key;
        client.DefaultRequestHeaders.Authorization=new("Bearer",key);
        var source=lifetime=new();
        var token=source.Token;
        try {
            var proc=process=new Process {StartInfo=psi};
            void Write(object sender, DataReceivedEventArgs e) {
                if(e.Data is string line) Log?.Invoke(line.Replace(key,"[redacted]"));
            }
            proc.OutputDataReceived+=Write;
            proc.ErrorDataReceived+=Write;
            proc.EnableRaisingEvents=true;
            proc.Exited+=(_,_)=>Log?.Invoke("Backend exited.");
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            while(true) {
                timeout.Token.ThrowIfCancellationRequested();
                if(proc.HasExited) throw new InvalidOperationException("Backend exited during loading. Check the log.");
                try {
                    using var reply=await client.GetAsync(address+"/health",timeout.Token);
                    token.ThrowIfCancellationRequested();
                    if(reply.IsSuccessStatusCode && !proc.HasExited) {ready=true; return;}
                } catch(HttpRequestException) { }
                await Task.Delay(600, timeout.Token);
            }
        } catch { if (source==lifetime) Stop(); throw; }
    }

    public async Task<string> ChatAsync(string prompt)
    {
        if(!Running || lifetime is null) throw new InvalidOperationException("Start the model first.");
        var token=lifetime.Token;
        var request=new { model="local",messages=new[]{new {role="user",content=prompt}},stream=false,max_tokens=1024 };
        using var response=await client.PostAsJsonAsync(address+"/v1/chat/completions",request,token);
        response.EnsureSuccessStatusCode();
        using var data=JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return data.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"";
    }

    public void Stop()
    {
        ready=false;
        lifetime?.Cancel();
        lifetime?.Dispose();
        lifetime=null;
        if(process is null) return;
        try { if(!process.HasExited) process.Kill(true); }
        catch(InvalidOperationException) { }
        finally { process.Dispose(); process=null; }
    }
    public void Dispose() { Stop(); client.Dispose(); }
}
