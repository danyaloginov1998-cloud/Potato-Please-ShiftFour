using System;
using System.IO;
using System.Net;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Win32;

internal static class Package {
    internal const string Version="0.2.4";
    internal const string Url="https://builds.bepinex.dev/projects/bepinex_be/794/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794%2B54792c7.zip";
    const string ZipHash="0DB23E255F957D8C8E1EB5FA4C3A02487B14B9440EB2864ABF30E9EC76CA1F60";
    const string ModHash="00427384721724D9E36123E2E794AD23AC1EB7934600DE4E6115A2EB02E0FD12";
    const string Mod=@"BepInEx\plugins\ShiftFour.dll";
    const string Legacy=@"BepInEx\plugins\PotatoFour.dll";
    static readonly string[] Old={"5F1498D79332C6C415100598205055230E9EEA5A6CE63FACF71C499BFA707C8F","DF5660515485DF37DFE3BDB554011154E69805C4C58406E951EF3D98B58FA337","1B630F8AF27D49AAEA96EB29FA60D7DADD733AC71AC1CA23994994EB621C59F1","F1424F1DB9F1790A2A3967D4DFE7748F72D14072B809B4C100A0842F94DCB882"};
    static string Hash(Stream stream){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");}
    internal static string Hash(string file){using(var s=File.OpenRead(file))return Hash(s);}
    static void Check(bool ok,string error){if(!ok)throw new InvalidOperationException(error);}
    static string Field(string text,string key)=>Regex.Match(text,"(?im)^\\s*\""+key+"\"\\s*\"([^\"]+)\"").Groups[1].Value;
    internal static string Find(){
        var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try{var s=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;if(!String.IsNullOrEmpty(s))dirs.Add(s);}catch{}
        dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach(var root in dirs.ToArray())try{
            var vdf=Path.Combine(root,@"steamapps\libraryfolders.vdf");
            if(File.Exists(vdf))foreach(Match m in Regex.Matches(File.ReadAllText(vdf),"(?im)^\\s*\"path\"\\s*\"([^\"]+)\"")){
                var s=m.Groups[1].Value.Replace(@"\\",@"\");if(Regex.IsMatch(s,@"^[A-Za-z]:[\\/]"))dirs.Add(s);
            }
        }catch{}
        foreach(var root in dirs)try{
            string sa=Path.Combine(root,"steamapps"),mf=Path.Combine(sa,"appmanifest_5266240.acf");
            if(!File.Exists(mf))continue;
            var folder=Field(File.ReadAllText(mf),"installdir");
            if(folder.Length==0||Path.GetFileName(folder)!=folder)continue;
            var dir=Path.GetFullPath(Path.Combine(sa,"common",folder));
            if(File.Exists(Path.Combine(dir,"PotatoPlease.exe")))return dir;
        }catch{}
        return "";
    }
    internal static bool Playing(){
        var all=Process.GetProcessesByName("PotatoPlease");
        foreach(var p in all)p.Dispose();
        return all.Length>0;
    }
    static string Safe(string root,string relative){
        var path=Path.GetFullPath(Path.Combine(root,relative));
        Check(path.StartsWith(root+@"\",StringComparison.OrdinalIgnoreCase)&&!relative.Contains(":"),"Некорректный путь.");
        for(var f=path;f!=null;f=Path.GetDirectoryName(f)){
            if(File.Exists(f)||Directory.Exists(f))Check((File.GetAttributes(f)&FileAttributes.ReparsePoint)==0,"Папка содержит перенаправление: "+f);
            if(f.Equals(root,StringComparison.OrdinalIgnoreCase))break;
        }
        return path;
    }
    internal static string Validate(string dir,bool disable){
        Check(!String.IsNullOrWhiteSpace(dir),"Выберите PotatoPlease.exe из библиотеки Steam.");
        string root=Path.GetFullPath(dir).TrimEnd('\\');
        Check(Regex.IsMatch(root,@"^[A-Za-z]:\\") && File.Exists(Safe(root,"PotatoPlease.exe")) && File.Exists(Safe(root,"GameAssembly.dll")),"Выберите папку установленной игры Potato Please.");
        var info=File.ReadAllLines(Safe(root,@"PotatoPlease_Data\app.info"));
        Check(info.Length>=2&&info[0]=="GoldenHorn"&&info[1]=="PotatoPlease","Это другая игра.");
        string mf=Path.GetFullPath(Path.Combine(root,@"..\..\appmanifest_5266240.acf"));
        Check(File.Exists(mf),"Не найден манифест Steam. Выберите установленную копию игры.");
        string acf=File.ReadAllText(mf);
        Check(Field(acf,"appid")=="5266240"&&String.Equals(Field(acf,"installdir"),Path.GetFileName(root),StringComparison.OrdinalIgnoreCase),"Папка не соответствует игре Steam.");
        if(!disable)Check(Field(acf,"buildid")=="27472095","Эта сборка игры не проверена. Требуется Potato Please 1.1.1, Steam 27472095.");
        return root;
    }
    static Dictionary<string,string> ReadConfig(string root){
        string path=Safe(root,"doorstop_config.ini");
        Check(File.Exists(path),"Отсутствует doorstop_config.ini. Проверьте установку BepInEx №794.");
        var cfg=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var needed=new HashSet<string>(new[]{"General.enabled","General.target_assembly","Il2Cpp.coreclr_path","Il2Cpp.corlib_dir"},StringComparer.OrdinalIgnoreCase);
        string section="";
        foreach(string raw in File.ReadLines(path)){
            var line=raw.Trim();
            if(line==""||line[0]=='#'||line[0]==';')continue;
            if(line.StartsWith("[")&&line.EndsWith("]")){section=line.Substring(1,line.Length-2).Trim();continue;}
            int eq=line.IndexOf('=');
            if(eq<1)continue;
            string key=section+"."+line.Substring(0,eq).Trim();
            if(!needed.Contains(key))continue;
            Check(!cfg.ContainsKey(key),"Повтор параметра "+key+" в doorstop_config.ini. Установка остановлена.");
            cfg.Add(key,line.Substring(eq+1).Trim().Replace('/','\\'));
        }
        foreach(string key in needed)Check(cfg.ContainsKey(key),"В doorstop_config.ini отсутствует параметр "+key+".");
        return cfg;
    }
    static void CheckLoaderParts(string root){
        using(var rd=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("LoaderFiles"))){
            int count=0;
            string line;
            while((line=rd.ReadLine())!=null){
                string relative=line.Substring(65),path=Safe(root,relative);
                Check(File.Exists(path),"BepInEx установлен не полностью. Отсутствует "+relative+".");
                Check(Hash(path)==line.Substring(0,64),"Версия файла "+relative+" отличается от BepInEx №794. Файлы не заменены.");
                count++;
            }
            Check(count==220,"Список компонентов установщика неполный.");
        }
    }
    static void CheckPlugins(string root){
        string dir=Safe(root,@"BepInEx\plugins");
        if(!Directory.Exists(dir))return;
        var dirs=new Stack<string>();dirs.Push(dir);
        while(dirs.Count!=0){
            string current=dirs.Pop();
            foreach(string path in Directory.EnumerateDirectories(current)){
                Check((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Папка модов содержит перенаправление. Проверьте "+path);
                dirs.Push(path);
            }
            foreach(string file in Directory.EnumerateFiles(current,"*.dll")){
                if(!file.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))continue;
                if(String.Equals(file,Safe(root,Mod),StringComparison.OrdinalIgnoreCase)||
                   String.Equals(file,Safe(root,Legacy),StringComparison.OrdinalIgnoreCase))continue;
                string name=Path.GetFileNameWithoutExtension(file);
                if(!name.Equals("ShiftFour",StringComparison.OrdinalIgnoreCase)&&!name.Equals("PotatoFour",StringComparison.OrdinalIgnoreCase)){
                    try{name=AssemblyName.GetAssemblyName(file).Name;}
                    catch(BadImageFormatException){continue;}
                    catch(FileLoadException){continue;}
                }
                Check(!name.Equals("ShiftFour",StringComparison.OrdinalIgnoreCase)&&!name.Equals("PotatoFour",StringComparison.OrdinalIgnoreCase),
                    "Найдена дополнительная копия мода. Переместите её за пределы BepInEx\\plugins и повторите установку.\r\n"+file);
            }
        }
    }
    internal static bool HasLoader(string root){
        foreach(var x in new[]{"MelonLoader","version.dll"}){
            string file=Safe(root,x);
            Check(!File.Exists(file)&&!Directory.Exists(file),"Обнаружен возможный конфликт загрузчиков ("+x+"). Файлы не изменены.");
        }
        if(!Directory.Exists(Safe(root,"BepInEx"))){
            foreach(var x in new[]{"winhttp.dll","doorstop_config.ini","dotnet",".doorstop_version","BepInEx"}){
                string file=Safe(root,x);
                Check(!File.Exists(file)&&!Directory.Exists(file),"Найден другой загрузчик или конфликт ("+x+"). Существующие файлы сохранены.");
            }
            return false;
        }
        var config=ReadConfig(root);
        Check(String.Equals(config["General.enabled"],"true",StringComparison.OrdinalIgnoreCase),"BepInEx отключён в разделе [General] файла doorstop_config.ini.");
        Check(String.Equals(config["General.target_assembly"],@"BepInEx\core\BepInEx.Unity.IL2CPP.dll",StringComparison.OrdinalIgnoreCase)
            && String.Equals(config["Il2Cpp.coreclr_path"],@"dotnet\coreclr.dll",StringComparison.OrdinalIgnoreCase)
            && String.Equals(config["Il2Cpp.corlib_dir"],@"dotnet",StringComparison.OrdinalIgnoreCase),
            "Пути в doorstop_config.ini отличаются от BepInEx Unity IL2CPP №794. Файлы не заменены.");
        CheckLoaderParts(root);
        return true;
    }
    static byte[] Loader(Action<string> report){
        const int size=40460870;
        var local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"loader.zip");
        byte[] data;
        if(File.Exists(local)){
            Check(new FileInfo(local).Length==size,"Неизвестная версия loader.zip рядом с установщиком.");
            data=File.ReadAllBytes(local);
        }else{
            report("Скачиваю BepInEx №794 · 38,6 МБ");
            var req=(HttpWebRequest)WebRequest.Create(Url);
            req.Timeout=30000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=false;
            using(var response=(HttpWebResponse)req.GetResponse())
            using(var src=response.GetResponseStream())
            using(var mem=new MemoryStream(size)){
                Check(response.StatusCode==HttpStatusCode.OK,"Сервер загрузчика недоступен.");
                var buf=new byte[65536];int n,last=0;
                while((n=src.Read(buf,0,buf.Length))>0){
                    Check(mem.Length+n<=size,"Размер архива не совпадает.");
                    mem.Write(buf,0,n);
                    int pct=(int)(100*mem.Length/size);if(pct>=last+2){last=pct;report("Загрузка BepInEx с builds.bepinex.dev   "+pct+"%");}
                }
                data=mem.ToArray();
            }
        }
        using(var s=new MemoryStream(data))Check(Hash(s)==ZipHash,"Проверка SHA-256 загрузчика не пройдена. Установка отменена.");
        return data;
    }
    static void Closed(){Check(!Playing(),"Сначала закройте Potato Please. Игра продолжает работать.");}
    internal static string Run(string folder,bool disable,Action<string> report) {
        using(var mutex=new System.Threading.Mutex(false,@"Local\PotatoPlease.ShiftFour.Setup")){
            try {Check(mutex.WaitOne(0),"Установщик уже работает. Дождитесь окончания первой установки.");}
            catch(System.Threading.AbandonedMutexException){}
            try {return Install(folder,disable,report);}
            finally{mutex.ReleaseMutex();}
        }
    }
    static string Install(string folder,bool disable,Action<string> report) {
        Closed();
        string root=Validate(folder,disable),dest=Safe(root,Mod),old=Safe(root,Legacy);
        Check(!Directory.Exists(dest)&&!Directory.Exists(old),"Вместо файла мода обнаружена папка.");
        string current=File.Exists(dest)?Hash(dest):"";
        Check(current=="" || current==ModHash || Old.Contains(current),"Неизвестный ShiftFour.dll. Он не будет заменён.");
        bool legacy=File.Exists(old);
        Check(!legacy||Hash(old)=="B0861859B3A78593FBB548C7888C02D7DBA41AB85E5F655E85B372C31BBC4F2B","Найден неизвестный PotatoFour.dll. Он не будет заменён.");
        CheckPlugins(root);
        if(disable&&current==""&&!legacy)return "Мод уже отключён.";
        byte[] zip=null;
        if(!disable){
            if(!HasLoader(root))zip=Loader(report);
            Closed();
            if(current==ModHash&&!legacy)return "Shift Four 0.2.4 уже установлен.";
        }
        var undo=new Stack<Action>();
        void Mk(string path){
            if(Directory.Exists(path))return;
            Mk(Path.GetDirectoryName(path));
            Directory.CreateDirectory(path);undo.Push(()=>Directory.Delete(path,false));
        }
        void Write(string rel,Stream input){
            string f=Safe(root,rel); Mk(Path.GetDirectoryName(f));
            using(var output=new FileStream(f,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                undo.Push(()=>File.Delete(f)); input.CopyTo(output);
            }
        }
        string backup=Safe(root,@"ShiftFour Backups\"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        void Save(string f){
            Mk(backup);string b=Path.Combine(backup,Path.GetFileName(f)+".bak");
            File.Move(f,b);undo.Push(()=>File.Move(b,f));
        }
        Closed();
        try{
            if(zip!=null){
                report("Установка BepInEx №794…");
                using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read)){
                    foreach(var e in archive.Entries){
                        if(e.Name==""||e.FullName=="changelog.txt")continue;
                        using(var input=e.Open())Write(e.FullName,input);
                    }
                }
                using(var input=new MemoryStream(Encoding.UTF8.GetBytes("[Logging.Console]\r\nEnabled = false\r\n\r\n[Logging.Disk]\r\nEnabled = true\r\n")))
                    Write(@"BepInEx\config\BepInEx.cfg",input);
                Check(HasLoader(root),"Не удалось проверить BepInEx.");
            }
            Closed();
            if(!disable)Validate(root,false);
            if(legacy)Save(old);
            if(current!=""&&(disable||current!=ModHash))Save(dest);
            if(!disable && current!=ModHash){
                report("Установка Shift Four…");
                Closed();
                using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload")){
                    Check(data!=null&&Hash(data)==ModHash,"Не удалось проверить мод.");
                    data.Position=0;Write(Mod,data);
                }
                Check(Hash(dest)==ModHash,"Копия мода повреждена.");
            }
            return (disable?"Мод отключён. Загрузчик сохранён.":"Shift Four 0.2.4 установлен. Запустите игру через Steam.")+
                (Directory.Exists(backup)?"\r\nРезервная копия: "+backup:"");
        }catch{
            bool restored=true;
            while(undo.Count>0)try{undo.Pop()();}catch{restored=false;}
            if(!restored)throw new IOException("Откат неполный. Проверьте папку игры и резервные копии: "+backup);
            throw;
        }
    }
}

