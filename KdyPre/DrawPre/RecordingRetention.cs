namespace DrawPre;

internal static class RecordingRetention
{
    private static readonly object gate=new();
    private static readonly Dictionary<string,int> leases=new(StringComparer.OrdinalIgnoreCase);
    private static bool Overlaps(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase)||a.StartsWith(b+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||b.StartsWith(a+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    private sealed class Lease(string path):IDisposable
    {
        private bool disposed;
        public void Dispose(){lock(gate){if(disposed)return;disposed=true;if(--leases[path]==0)leases.Remove(path);}}
    }
    public static IDisposable Protect(string path)
    {
        path=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
        lock(gate)
        {
            if(leases.Any(p=>p.Value<0&&Overlaps(p.Key,path)))throw new IOException("此过期记录正在清理，请选择其他记录。");
            leases[path]=leases.GetValueOrDefault(path)+1;return new Lease(path);
        }
    }
    public static int Cleanup(string root,DateTime utcNow,CancellationToken cancellation=default)
    {
        root=Path.GetFullPath(root);
        if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return 0;
        var cutoff=utcNow-TimeSpan.FromDays(7);var removed=0;
        foreach(var directory in Directory.EnumerateDirectories(root))
        {
            cancellation.ThrowIfCancellationRequested();
            var path=Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
            if(!string.Equals(Path.GetDirectoryName(path)?.TrimEnd(Path.DirectorySeparatorChar),root.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))continue;
            lock(gate){if(leases.Any(p=>Overlaps(p.Key,path)))continue;leases[path]=-1;}
            try
            {
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||!File.Exists(Path.Combine(path,"recording.json"))||!File.Exists(Path.Combine(path,"events.jsonl")))continue;
                var owned=false;
                using(var marker=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(path,"recording.json"))))
                {
                    owned=marker.RootElement.TryGetProperty("producer",out var producer)&&producer.GetString()=="DrawPre";
                    if(!owned&&System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),@"^\d{8}-\d{6}-\d{3}_.+_[0-9a-f]{32}$"))
                        owned=marker.RootElement.TryGetProperty("note",out var note)&&note.GetString()=="session.json is written after successful finalization";
                }
                var report=Path.Combine(path,"session.json");
                if(!owned&&File.Exists(report))
                    using(var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(report)))
                        owned=doc.RootElement.TryGetProperty("pluginVersion",out _)&&doc.RootElement.TryGetProperty("schemaVersion",out _)&&
                            doc.RootElement.TryGetProperty("playerDataPolicy",out _)&&doc.RootElement.TryGetProperty("skills",out _);
                if(!owned)continue;
                var safe=true;var newest=Directory.GetLastWriteTimeUtc(path);
                var pending=new Stack<string>();pending.Push(path);
                while(pending.Count>0&&safe)
                    foreach(var item in Directory.EnumerateFileSystemEntries(pending.Pop()))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        var attr=File.GetAttributes(item);
                        if((attr&FileAttributes.ReparsePoint)!=0){safe=false;break;}
                        var written=File.GetLastWriteTimeUtc(item);if(written>newest)newest=written;
                        if((attr&FileAttributes.Directory)!=0)pending.Push(item);
                    }
                if(!safe||newest>=cutoff)continue;
                cancellation.ThrowIfCancellationRequested();
                Directory.Delete(path,true);removed++;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){ }
            finally{lock(gate)leases.Remove(path);}
        }
        return removed;
    }
}
