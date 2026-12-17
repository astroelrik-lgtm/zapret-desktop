using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Net;
using System.Net.Http;
using System.IO.Compression;
using System.Web.Script.Serialization;

namespace ZapretDesktop {
static class Engine {
 public const string Builtin="2.0.0";
 public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
 public static readonly string Data=Path.Combine(Root,"Data");
 public static readonly string Engines=Path.Combine(Root,"Engines");
 public static readonly string[] UserFiles={"list-general-user.txt","list-exclude-user.txt","ipset-exclude-user.txt"};
 public static readonly UTF8Encoding Utf=new UTF8Encoding(false);
 public static readonly object LogLock=new object();
 public static void Log(string message){
  lock(LogLock)try{File.AppendAllText(Path.Combine(Data,"journal.txt"),DateTime.Now.ToString("dd.MM  HH:mm:ss")+"   "+message+Environment.NewLine,Utf);}catch(IOException){}
 }
 public static string Get(string key,string fallback){
  string file=Path.Combine(Data,key+".txt");return File.Exists(file)?File.ReadAllText(file).Trim():fallback;
 }
 public static void Put(string key,string value){
  string file=Path.Combine(Data,key+".txt"),tmp=file+"."+Guid.NewGuid().ToString("N");
  File.WriteAllText(tmp,value,Utf);
  if(File.Exists(file)) File.Replace(tmp,file,null);else File.Move(tmp,file);
 }
 public static string Dir(string version){
  if(!Regex.IsMatch(version,@"^\d{1,5}\.\d{1,5}\.\d{1,5}$"))throw new InvalidDataException("Неизвестный формат версии");
  return Path.Combine(Engines,"zapret-discord-youtube-"+version);
 }
 public static string[] Profiles(string folder){
  var files=Directory.GetFiles(folder,"general*.bat").Select(Path.GetFileName)
    .Where(x=>Regex.IsMatch(x,@"^general( \([A-Za-z0-9 _-]+\))?\.bat$"))
    .OrderBy(x=>x=="general.bat"?"":Regex.Replace(x,@"\d+",m=>m.Value.PadLeft(5,'0')),StringComparer.Ordinal).ToArray();
  if(files.Length==0||files.Length>128)throw new InvalidDataException("Не найдены поддерживаемые профили");
  return files;
 }
 public static string Label(string file){return file=="general.bat"?"General":Path.GetFileNameWithoutExtension(file).Substring(9).TrimEnd(')');}
 public static string Args(string folder,string file,bool game){
  var bat=File.ReadAllText(Path.Combine(folder,file));
  const string prefix="start \"zapret: %~n0\" /min \"%BIN%winws2.exe\" ";
  int at=bat.IndexOf(prefix,StringComparison.OrdinalIgnoreCase);
  if(at<0)throw new InvalidDataException("Изменился формат запуска Flowseal");
  string args=String.Join(" ",bat.Substring(at+prefix.Length).Split('\n').Select(x=>x.Trim().TrimEnd('^').TrimEnd())
    .Where(x=>x.Length>0&&!x.StartsWith("::")))
    .Replace("%LISTS%",@"..\lists\").Replace("%LUA%",@"..\lua\").Replace("%BIN%",@".\")
    .Replace("%GameFilterTCP%",game?"1024-65535":"12").Replace("%GameFilterUDP%",game?"1024-65535":"12")
    .Replace("%YoutubeWSOptions%","").Replace("%YoutubeWSProfile%","");
  if(args.Length>30000||args.Contains("%")||!args.StartsWith("--wf-")||args.Contains("\r")||
     args.Contains("\0")||!args.Contains("--lua-init="))throw new InvalidDataException("Параметры профиля не поддерживаются");
  return args;
 }
 public static string Hash(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
 public static string HashFile(string path){using(var s=File.OpenRead(path))return Hash(s);}
 static void Plain(string p){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Ссылки в папке движка запрещены");}
 public static void Validate(string folder,string version){
  Plain(folder);Plain(Path.Combine(folder,"bin"));Plain(Path.Combine(folder,"lua"));Plain(Path.Combine(folder,"lists"));
  var expected=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  if(version==Builtin){
   using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("trusted"))){
    string line;while((line=reader.ReadLine())!=null)expected.Add(line.Substring(65),line.Substring(0,64));
   }
  }else{
   var zip=Path.Combine(folder,"release.zip");
   var info=Fetch(version).GetAwaiter().GetResult();
   if(!String.Equals(HashFile(zip),info.hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Хеш архива не совпал");
   using(var z=ZipFile.OpenRead(zip))foreach(var entry in z.Entries){
    string rel=Relative(entry,version);
    if(rel!=null&&Code(rel))using(var stream=entry.Open())expected.Add(rel,Hash(stream));
   }
  }
  if(!expected.ContainsKey(@"bin\winws2.exe")||!expected.ContainsKey(@"bin\WinDivert64.sys"))throw new InvalidDataException("Неполная сборка Flowseal");
  foreach(var pair in expected){
   var p=Path.Combine(folder,pair.Key);Plain(p);
   if(HashFile(p)!=pair.Value)throw new InvalidDataException("Изменён файл "+pair.Key);
  }
  foreach(string sub in new[]{"bin","lua"}){
   string dir=Path.Combine(folder,sub);
   if(Directory.GetDirectories(dir).Length!=0)throw new InvalidDataException("Лишние каталоги в "+sub);
   foreach(string p in Directory.GetFiles(dir))if(!expected.ContainsKey(sub+@"\"+Path.GetFileName(p)))throw new InvalidDataException("Лишний файл "+p);
  }
  foreach(var file in Profiles(folder)){
   if(!expected.ContainsKey(file))throw new InvalidDataException("Неизвестная стратегия "+file);
   Args(folder,file,true);
  }
 }
 static bool Code(string name){return name.StartsWith(@"bin\")||name.StartsWith(@"lua\")||name.StartsWith("general")&&name.EndsWith(".bat");}
 static string Relative(ZipArchiveEntry entry,string version){
  var path=entry.FullName.Replace('\\','/');
  var prefix="zapret-discord-youtube-"+version+"/";
  if(!path.StartsWith(prefix,StringComparison.Ordinal)||path.Contains("..")||path.Contains(":"))throw new InvalidDataException("Небезопасный путь в ZIP");
  var name=path.Substring(prefix.Length);
  if(name.Length==0||name.EndsWith("/"))return null;
  if(!Regex.IsMatch(name,@"^[a-zA-Z0-9_ ()\-./]+$")||name.Split('/').Any(s=>s.Length==0||s.EndsWith(".")||s.EndsWith(" ")||Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))throw new InvalidDataException("Путь не поддерживается");
  return name.Replace('/','\\');
 }
 public class Release {public string version,hash,url;}
 public static HttpClient Client(int seconds){
  var client=new HttpClient(new HttpClientHandler{UseCookies=false});
  client.Timeout=TimeSpan.FromSeconds(seconds);client.DefaultRequestHeaders.UserAgent.ParseAdd("ZapretDesktop/1.0");return client;
 }
 public static async Task<Release> Fetch(string ver){
  using(var c=Client(14)){
   c.MaxResponseContentBufferSize=1500000;
   string json=await c.GetStringAsync("https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/"+(ver==null?"latest":"tags/"+ver)).ConfigureAwait(false);
   var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
   var version=(string)data["tag_name"];Dir(version);
   if((ver!=null&&version!=ver)||(bool)data["draft"]||(bool)data["prerelease"])throw new InvalidDataException("Необычный тип выпуска");
   string name="zapret-discord-youtube-"+version+".zip";
   foreach(Dictionary<string,object> a in (System.Collections.IEnumerable)data["assets"]){
    if((string)a["name"]!=name)continue;
    var digest=a["digest"] as string;
    if(digest==null||!Regex.IsMatch(digest,@"^sha256:[0-9a-f]{64}$"))break;
    return new Release{version=version,hash=digest.Substring(7),url="https://github.com/Flowseal/zapret-discord-youtube/releases/download/"+version+"/"+name};
   }
   throw new InvalidDataException("Нет ZIP с контрольной суммой GitHub");
  }
 }
 public static void Unpack(string zip,string dir,Release r){
  if(!String.Equals(HashFile(zip),r.hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Неверная контрольная сумма ZIP");
  using(var archive=ZipFile.OpenRead(zip)){
   long total=0;if(archive.Entries.Count>1200)throw new InvalidDataException("Слишком много файлов");
   foreach(var entry in archive.Entries){
    string rel=Relative(entry,r.version);if(rel==null)continue;
    if((total+=entry.Length)>100000000)throw new InvalidDataException("Слишком большой архив");
    var target=Path.Combine(dir,rel);
    Directory.CreateDirectory(Path.GetDirectoryName(target));entry.ExtractToFile(target,false);
   }
  }
  foreach(string file in UserFiles){
   var p=Path.Combine(dir,"lists",file);if(!File.Exists(p))File.WriteAllText(p,file.StartsWith("ipset")?"203.0.113.113/32\r\n":"domain.example.abc\r\n",Utf);
  }
 }
 public static async Task Stage(Release r){
  string final=Dir(r.version);
  if(Directory.Exists(final)){await Task.Run(()=>Validate(final,r.version));return;}
  string temp=Path.Combine(Engines,"stage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
  string zip=Path.Combine(temp,"release.zip");
  using(var c=Client(55)){c.MaxResponseContentBufferSize=32000000;var bytes=await c.GetByteArrayAsync(r.url);File.WriteAllBytes(zip,bytes);}
  await Task.Run(()=>{Unpack(zip,temp,r);Validate(temp,r.version);Directory.Move(temp,final);});
 }
 public static void SyncLists(string from,string to){
  foreach(string file in UserFiles){
   string target=Path.Combine(to,"lists",file);
   if(File.Exists(target))File.Copy(target,Path.Combine(Data,Guid.NewGuid().ToString("N")+"-"+file));
   File.Copy(Path.Combine(from,"lists",file),target,true);
  }
  if(new FileInfo(Path.Combine(from,@"lists\ipset-all.txt")).Length==0)
    File.WriteAllText(Path.Combine(to,@"lists\ipset-all.txt"),"",Utf);
 }
 public static bool Foreign(){return Process.GetProcessesByName("winws2").Length>0||Process.GetProcessesByName("winws").Length>0;}
}
}
