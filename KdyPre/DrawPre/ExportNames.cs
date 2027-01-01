namespace DrawPre;

internal static class ExportNames
{
    public static bool IsDefault(string? name)=>string.IsNullOrWhiteSpace(name)||name.Trim().Equals("ARR",StringComparison.OrdinalIgnoreCase);
    public static string Safe(string? name)
    {
        var text=string.Concat((name??"").Select(c=>Path.GetInvalidFileNameChars().Contains(c)||char.IsControl(c)?'_':c)).Trim().TrimEnd('.',' ');
        if(text.Length>64)text=text[..64].TrimEnd('.',' ');
        if(text.Length==0)text="未命名副本";
        var stem=text.Split('.')[0].ToUpperInvariant();
        if(stem is "CON" or "PRN" or "AUX" or "NUL" || System.Text.RegularExpressions.Regex.IsMatch(stem,"^(COM|LPT)[1-9]$"))text="_"+text;
        return text;
    }
    public static string Available(string folder,string name,string extension)
    {
        var stem=Safe(name);
        for(var i=1;i<10000;i++)
        {
            var path=Path.Combine(folder,stem+(i==1?"":$"（{i}）")+extension);
            var basePath=Path.Combine(folder,Path.GetFileNameWithoutExtension(path));
            if(!File.Exists(path)&&!Directory.Exists(path)&&!File.Exists(basePath+".json")&&!File.Exists(basePath+".rules.json"))return path;
        }
        throw new IOException("同名导出文件过多，请更换显示名。");
    }
    public static FileStream CreateScript(string folder,string name,out string path)
    {
        for(var attempt=0;attempt<100;attempt++)
        {
            path=Available(folder,name,".cs");
            try{return new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);}
            catch(IOException)when(File.Exists(path)){ }
        }
        throw new IOException("无法取得独立的导出文件名，请稍后重试。");
    }
}
