using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace AmpereDesktop;

public sealed record Card(int Index,string Name,string Uuid,int Used,int Total,int Busy,double Temp,double Watts);
public static class GpuSampler
{
    public static async Task<Card[]> ReadAsync(CancellationToken ct)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(6000);
        var cmd=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe")) {
            CreateNoWindow=true, UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true,
            ArgumentList={"--query-gpu=index,name,uuid,memory.used,memory.total,utilization.gpu,temperature.gpu,power.draw","--format=csv,noheader,nounits"}
        };
        using var proc=Process.Start(cmd)??throw new IOException("NVIDIA telemetry unavailable.");
        try {
            var stdout=proc.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr=proc.StandardError.ReadToEndAsync(timeout.Token);
            await proc.WaitForExitAsync(timeout.Token);
            if(proc.ExitCode!=0) throw new IOException(await stderr);
            return Parse(await stdout);
        } finally { if(!proc.HasExited) proc.Kill(); }
    }

    public static Card[] Parse(string csv)
    {
        static double Number(string s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var d)&&double.IsFinite(d)?d:-1;
        return csv.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Select(line=>line.Split(',',StringSplitOptions.TrimEntries))
            .Where(t=>t.Length==8 && int.TryParse(t[0],out _))
            .Select(t=>new Card(int.Parse(t[0]),t[1].Replace("NVIDIA GeForce ",""),t[2],
              (int)Number(t[3]),(int)Number(t[4]),(int)Number(t[5]),Number(t[6]),Number(t[7]))).ToArray();
    }
}
