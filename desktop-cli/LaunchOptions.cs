namespace AmpereDesktop;

public sealed record LaunchOptions(string Server, string Model, string Devices, int Context, int Port)
{
    public static LaunchOptions? Parse(string[] args)
    {
        if (args.Length == 1 && args[0] == "--help") return null;
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (!a.StartsWith("--", StringComparison.Ordinal) || a.Length < 3)
                throw new ArgumentException($"Invalid argument: {a}");
            var name = a[2..];
            if (name is not ("server" or "model" or "gpus" or "context" or "port"))
                throw new ArgumentException($"Invalid switch name: {a}");
            if (i + 1 >= args.Length || args[i+1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing value for {a}");
            if (!map.TryAdd(name, args[++i]))
                throw new ArgumentException($"Duplicate switch: --{name}");
        }
        if (!map.ContainsKey("server")) throw new ArgumentException("Missing required switch: --server");
        if (!map.ContainsKey("model")) throw new ArgumentException("Missing required switch: --model");
        var server = map["server"];
        var model = map["model"];
        if (string.IsNullOrWhiteSpace(server)) throw new ArgumentException("Empty value for --server");
        if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("Empty value for --model");
        var devices = map.ContainsKey("gpus") ? map["gpus"] : "0";
        if (!IsValidGpuList(devices)) throw new ArgumentException($"Invalid GPU list: {devices}");
        var context = map.ContainsKey("context") ? ParseInt(map["context"], 512, 1048576, "--context") : 32768;
        var port = map.ContainsKey("port") ? ParseInt(map["port"], 1024, 65535, "--port") : 8901;
        return new LaunchOptions(server, model, devices, context, port);
    }

    private static int ParseInt(string val, int min, int max, string label)
    {
        if (!int.TryParse(val, out var n) || n < min || n > max)
            throw new ArgumentException($"Invalid {label} value: {val}");
        return n;
    }

    private static bool IsValidGpuList(string val)
    {
        if (string.IsNullOrWhiteSpace(val)) return false;
        var parts = val.Split(',', StringSplitOptions.None);
        if (parts.Distinct().Count() != parts.Length) return false;
        foreach (var p in parts)
        {
            if (!int.TryParse(p, out _)) return false;
            if (!p.All(c => c is >= '0' and <= '9')) return false;
            if (p.Length > 1 && p[0] == '0') return false;
        }
        return true;
    }
}
