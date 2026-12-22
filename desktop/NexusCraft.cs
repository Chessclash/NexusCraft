using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("NexusCraft Desktop")]
[assembly: AssemblyDescription("Lokale Prism-Launcher-Oberfläche für Minecraft Java")]
[assembly: AssemblyCompany("NexusCraft")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace NexusCraft {
    [DataContract] public class Accounts { [DataMember(Name="accounts")] public List<Account> Items; }
    [DataContract] public class Account {
        [DataMember(Name="type")] public string Type;
        [DataMember(Name="profile")] public Player Player;
        [DataMember(Name="entitlement")] public Entitlement Entitlement;
    }
    [DataContract] public class Player { [DataMember(Name="name")] public string Name; }
    [DataContract] public class Entitlement {
        [DataMember(Name="canPlayMinecraft")] public bool CanPlay;
        [DataMember(Name="ownsMinecraft")] public bool Owns;
    }
    [DataContract] public class Pack { [DataMember(Name="components")] public List<Component> Components; }
    [DataContract] public class Component {
        [DataMember(Name="uid")] public string Uid;
        [DataMember(Name="version")] public string Version;
    }
    [DataContract] public class WebData { [DataMember(Name="profiles")] public List<WebPlan> Profiles; }
    [DataContract] public class WebPlan {
        [DataMember(Name="name")] public string Name;
        [DataMember(Name="version")] public string Version;
        [DataMember(Name="loader")] public string Loader;
    }
    public class Instance {
        public string Id, Name, Version, Loader;
    }
    [DataContract] public class Settings {
        [DataMember] public string Prism;
        [DataMember] public string Root;
        [DataMember] public List<WebPlan> Plans;
    }
    public static class Core {
        public static T Read<T>(string path) where T:class {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
                if (stream.Length > 8 * 1024 * 1024) throw new InvalidDataException("Datei zu groß.");
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
            }
        }
        public static List<string> Players(string root) {
            var path = Path.Combine(root,"accounts.json");
            if (!File.Exists(path)) return new List<string>();
            var data = Read<Accounts>(path);
            return (data == null || data.Items == null ? new List<Account>() : data.Items)
                .Where(a=>a!=null && a.Type=="MSA" && a.Player!=null && a.Entitlement!=null &&
                    a.Entitlement.CanPlay && a.Player.Name!=null && Regex.IsMatch(a.Player.Name,@"\A[A-Za-z0-9_]{1,16}\z"))
                .Select(a=>a.Player.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).ToList();
        }
        public static Dictionary<string,string> Ini(string path) {
            var values = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return values;
            if (new FileInfo(path).Length>1024*1024) throw new InvalidDataException();
            foreach(string line in File.ReadLines(path)) {
                int i=line.IndexOf('=');
                if (i>0 && !line.TrimStart().StartsWith("#") && !line.TrimStart().StartsWith(";")) {
                    string value=line.Substring(i+1).Trim().Trim('"');
                    if(value.StartsWith("@String(") && value.EndsWith(")")) value=value.Substring(8,value.Length-9);
                    values[line.Substring(0,i).Trim()]=value.Replace("\\\\","\\");
                }
            }
            return values;
        }
        public static string Val(Dictionary<string,string> d,string key,string def) { string v; return d.TryGetValue(key,out v)&&!String.IsNullOrWhiteSpace(v)?v:def; }
        public static string InstanceDir(string root) {
            var config=Ini(Path.Combine(root,"prismlauncher.cfg"));
            var dir=Val(config,"InstanceDir","instances");
            return Path.GetFullPath(Path.IsPathRooted(dir)?dir:Path.Combine(root,dir));
        }
        public static List<Instance> Instances(string root) {
            var result=new List<Instance>();
            string dir=InstanceDir(root);
            if(!Directory.Exists(dir)) return result;
            foreach(string folder in Directory.EnumerateDirectories(dir)) {
                string id=Path.GetFileName(folder);
                if(String.IsNullOrEmpty(id)||id.StartsWith("-")||id.IndexOfAny(new[]{'"','\r','\n'})>=0) continue;
                try {
                    string cfg=Path.Combine(folder,"instance.cfg"), pack=Path.Combine(folder,"mmc-pack.json");
                    if(!File.Exists(cfg)||!File.Exists(pack)) continue;
                    var info=Read<Pack>(pack);
                    if(info==null || info.Components==null) continue;
                    var game=info.Components.FirstOrDefault(c=>c!=null&&c.Uid=="net.minecraft");
                    if(game==null || String.IsNullOrWhiteSpace(game.Version)) continue;
                    var loaders=new Dictionary<string,string>{{"net.fabricmc.fabric-loader","Fabric"},{"net.minecraftforge","Forge"},{"net.neoforged","NeoForge"},{"org.quiltmc.quilt-loader","Quilt"},{"com.mumfrey.liteloader","LiteLoader"}};
                    var loader=info.Components.FirstOrDefault(c=>c!=null&&c.Uid!=null&&loaders.ContainsKey(c.Uid));
                    result.Add(new Instance{Id=id,Name=Val(Ini(cfg),"name",id),Version=game.Version,Loader=loader==null?"Vanilla":loaders[loader.Uid]});
                } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(SerializationException) {} catch(System.Xml.XmlException) {} catch(FormatException) {}
            }
            return result.OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        // Windows CommandLineToArgvW-compatible argument escaping. No command shell.
        public static string Arg(string value) {
            if(value==null) throw new ArgumentNullException("value");
            if(value.IndexOf('\0')>=0) throw new ArgumentException("Ungültiges Argument.");
            var b=new StringBuilder(); b.Append('"');int slashes=0;
            foreach(char c in value) {
                if(c=='\\') { slashes++; continue; }
                if(c=='"') { b.Append('\\',slashes*2+1);b.Append('"'); }
                else { b.Append('\\',slashes);b.Append(c); }
                slashes=0;
            }
            b.Append('\\',slashes*2);b.Append('"');return b.ToString();
        }
        public static bool ValidPrism(string exe) {
            return !String.IsNullOrWhiteSpace(exe)&&Path.IsPathRooted(exe)&&File.Exists(exe)&&String.Equals(Path.GetFileName(exe),"prismlauncher.exe",StringComparison.OrdinalIgnoreCase);
        }
        public static string Discover() {
            return new[]{
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","PrismLauncher","prismlauncher.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PrismLauncher","prismlauncher.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"PrismLauncher","prismlauncher.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PrismLauncher","prismlauncher.exe"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"prismlauncher.exe")
            }.FirstOrDefault(ValidPrism)??"";
        }
        public static string DefaultRoot() { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"PrismLauncher"); }
        public static string StatePath() {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NexusCraft","desktop-settings.json");
        }
        public static Settings LoadSettings() {
            try { return Read<Settings>(StatePath())??new Settings(); } catch { return new Settings(); }
        }
        public static void SaveSettings(Settings s) {
            var path=StatePath(); Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var f=File.Create(path)) new DataContractJsonSerializer(typeof(Settings)).WriteObject(f,s);
        }
        public static ProcessStartInfo StartInfo(string exe,string root,string id,string player) {
            if(!ValidPrism(exe)) throw new InvalidOperationException("Prism Launcher fehlt.");
            if(!Path.IsPathRooted(root)) throw new InvalidOperationException("Ungültiger Datenordner.");
            string args="--dir "+Arg(root);
            if(id!=null) {
                if(!Players(root).Contains(player,StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException("Bitte zuerst ein Microsoft-Konto mit Minecraft in Prism anmelden.");
                if(!Instances(root).Any(i=>i.Id==id)) throw new InvalidOperationException("Die Instanz wurde nicht gefunden.");
                args+=" --launch "+Arg(id)+" --profile "+Arg(player);
            }
            return new ProcessStartInfo(exe,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)};
        }
    }
    public sealed class Launcher : Form {
        static readonly Color Bg=Color.FromArgb(17,21,30), PanelBg=Color.FromArgb(29,36,49), Fg=Color.FromArgb(236,243,250), Muted=Color.FromArgb(163,180,199), Green=Color.FromArgb(111,231,173);
        readonly Settings prefs;
        readonly Label status=new Label(), paths=new Label(), hint=new Label(), count=new Label();
        readonly ComboBox accounts=new ComboBox();
        readonly ListView instances=new ListView(), plans=new ListView();
        readonly TabControl tabs=new TabControl();
        readonly Button launch=new Button(), openPrism=new Button();
        List<WebPlan> imported=new List<WebPlan>();
        bool activating;
        public Launcher() {
            prefs=Core.LoadSettings();
            imported=prefs.Plans??new List<WebPlan>();
            if(!Core.ValidPrism(prefs.Prism)) prefs.Prism=Core.Discover();
            if(String.IsNullOrWhiteSpace(prefs.Root)||!Path.IsPathRooted(prefs.Root)) {
                string portable=String.IsNullOrWhiteSpace(prefs.Prism)?"":Path.GetDirectoryName(prefs.Prism);
                prefs.Root=!String.IsNullOrWhiteSpace(portable) && (File.Exists(Path.Combine(portable,"portable.txt"))||File.Exists(Path.Combine(portable,"prismlauncher.cfg")))?portable:Core.DefaultRoot();
            }
            Text="NexusCraft | Desktop"; StartPosition=FormStartPosition.CenterScreen;
            Size=new Size(1020,720);MinimumSize=new Size(820,620);
            BackColor=Bg;ForeColor=Fg;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
            var main=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=1,RowCount=7,BackColor=Bg};
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,58)); main.RowStyles.Add(new RowStyle(SizeType.Absolute,70));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,64));main.RowStyles.Add(new RowStyle(SizeType.Absolute,32));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,72));main.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            Controls.Add(main);
            var head=new Label{Text="NEXUSCRAFT  /  DESKTOP",Font=new Font("Segoe UI",22,FontStyle.Bold),ForeColor=Green,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
            main.Controls.Add(head,0,0);
            var accountPanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,BackColor=PanelBg,Padding=new Padding(12,5,12,5)};
            accountPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));accountPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));accountPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,168));
            accountPanel.RowStyles.Add(new RowStyle(SizeType.Percent,50));accountPanel.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            var accountTitle=new Label{Text="Microsoft / Minecraft Java",Dock=DockStyle.Fill,ForeColor=Fg,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",11,FontStyle.Bold)};
            status.Dock=DockStyle.Fill;status.ForeColor=Muted;status.TextAlign=ContentAlignment.MiddleLeft;
            accounts.DropDownStyle=ComboBoxStyle.DropDownList;accounts.Dock=DockStyle.Fill;accounts.BackColor=PanelBg;accounts.ForeColor=Fg;
            accounts.SelectedIndexChanged+=(s,e)=>UpdateLaunch();
            accountPanel.Controls.Add(accountTitle,0,0);accountPanel.Controls.Add(status,0,1);accountPanel.Controls.Add(accounts,1,1);
            SetupButton(openPrism,"In Prism anmelden",()=>RunPrism(null,null),false); openPrism.Dock=DockStyle.Fill;
            accountPanel.Controls.Add(openPrism,2,0);accountPanel.SetRowSpan(openPrism,2);main.Controls.Add(accountPanel,0,1);
            var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,BackColor=Bg,Padding=new Padding(0,7,0,0)};
            tools.Controls.Add(Make("Prism auswählen",ChoosePrism,142));tools.Controls.Add(Make("Datenordner",ChooseRoot,122));tools.Controls.Add(Make("Aktualisieren",RefreshAll,126));tools.Controls.Add(Make("Prism herunterladen",()=>OpenUrl("https://prismlauncher.org/download/windows/"),172));tools.Controls.Add(Make("Web-Katalog",()=>OpenUrl("https://chessclash.github.io/NexusCraft/"),112));
            paths.AutoEllipsis=true;paths.ForeColor=Muted;paths.Dock=DockStyle.Fill;
            var setup=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};setup.RowStyles.Add(new RowStyle(SizeType.Absolute,42));setup.RowStyles.Add(new RowStyle(SizeType.Percent,100));setup.Controls.Add(tools,0,0);setup.Controls.Add(paths,0,1);main.Controls.Add(setup,0,2);
            count.Dock=DockStyle.Fill;count.TextAlign=ContentAlignment.MiddleLeft;count.ForeColor=Green;main.Controls.Add(count,0,3);
            tabs.Dock=DockStyle.Fill;
            var real=new TabPage("Installierte Profile"){BackColor=PanelBg,ForeColor=Fg};var web=new TabPage("Web-Profilpläne"){BackColor=PanelBg,ForeColor=Fg};
            SetupList(instances,new[]{"Profil","Minecraft","Loader","Instanz-ID"});SetupList(plans,new[]{"Profilplan","Minecraft","Loader","Status"});
            instances.SelectedIndexChanged+=(s,e)=>UpdateLaunch();instances.DoubleClick+=(s,e)=>{if(launch.Enabled) LaunchSelected();};
            real.Controls.Add(instances);web.Controls.Add(plans);
            var importBar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=46,BackColor=PanelBg};
            importBar.Controls.Add(Make("Web-Export importieren",Import,190));importBar.Controls.Add(Make("Passende Instanz wählen",FindMatch,206));web.Controls.Add(importBar);
            tabs.TabPages.Add(real);tabs.TabPages.Add(web);tabs.SelectedIndexChanged+=(s,e)=>UpdateLaunch();main.Controls.Add(tabs,0,4);
            var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,BackColor=Bg};
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));
            hint.ForeColor=Muted;hint.Dock=DockStyle.Fill;hint.TextAlign=ContentAlignment.MiddleLeft;
            SetupButton(launch,"MINECRAFT STARTEN",LaunchSelected,true);launch.Dock=DockStyle.Fill;launch.Margin=new Padding(8,10,0,10);
            bottom.Controls.Add(hint,0,0);bottom.Controls.Add(launch,1,0);main.Controls.Add(bottom,0,5);
            main.Controls.Add(new Label{Text="Lokal auf deinem PC. NexusCraft speichert keine Microsoft-Passwörter oder Anmeldetoken.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,6);
            Shown+=(s,e)=>RefreshAll();
            Activated+=(s,e)=>{if(!activating&&IsHandleCreated&&Visible) RefreshAll();};
        }
        void SetupList(ListView list,string[] headers) {
            list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.HideSelection=false;list.MultiSelect=false;list.BackColor=PanelBg;list.ForeColor=Fg;list.BorderStyle=BorderStyle.None;
            foreach(string header in headers) list.Columns.Add(header,header.StartsWith("Profil")?245:150);
        }
        void SetupButton(Button b,string title,Action action,bool primary) {
            b.Text=title;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=primary?Green:PanelBg;b.ForeColor=primary?Color.FromArgb(10,32,25):Fg;b.Font=new Font("Segoe UI",10,FontStyle.Bold);
            b.Click+=(s,e)=>{try{action();}catch(Exception){MessageBox.Show(this,"Aktion konnte nicht abgeschlossen werden. Bitte prüfe Prism und versuche es erneut.","NexusCraft",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        }
        Button Make(string title,Action action,int width) { var b=new Button{Width=width,Height=32,Margin=new Padding(0,0,6,0)};SetupButton(b,title,action,false);return b; }
        void OpenUrl(string uri) { Process.Start(new ProcessStartInfo(uri){UseShellExecute=true}); }
        void Save() { try{Core.SaveSettings(prefs);}catch{ } }
        void ChoosePrism() {
            using(var d=new OpenFileDialog{Title="Prism Launcher auswählen",Filter="Prism Launcher (prismlauncher.exe)|prismlauncher.exe",CheckFileExists=true,FileName="prismlauncher.exe"}) {
                if(d.ShowDialog(this)!=DialogResult.OK) return;
                if(!Core.ValidPrism(d.FileName)){MessageBox.Show(this,"Bitte prismlauncher.exe auswählen.");return;}
                prefs.Prism=d.FileName;
                string dir=Path.GetDirectoryName(prefs.Prism);
                if(File.Exists(Path.Combine(dir,"portable.txt"))||File.Exists(Path.Combine(dir,"prismlauncher.cfg"))) prefs.Root=dir;
                Save();RefreshAll();
            }
        }
        void ChooseRoot() {
            using(var d=new FolderBrowserDialog{Description="Prism-Datenordner mit accounts.json und prismlauncher.cfg wählen",SelectedPath=prefs.Root,ShowNewFolderButton=false}) {
                if(d.ShowDialog(this)!=DialogResult.OK)return;prefs.Root=d.SelectedPath;Save();RefreshAll();
            }
        }
        void RefreshAll() {
            if(activating)return;activating=true;
            try {
                string before=accounts.SelectedItem as string;
                string selected=SelectedInstance()==null?null:SelectedInstance().Id;
                List<string> players;
                try {players=Core.Players(prefs.Root);status.Text=players.Count>0?"Minecraft-Konto in Prism hinterlegt":"Anmeldung erforderlich";}
                catch {players=new List<string>();status.Text="Kontodaten nicht lesbar – Prism prüfen";}
                accounts.Items.Clear();foreach(var player in players)accounts.Items.Add(player);
                if(players.Count>0)accounts.SelectedIndex=Math.Max(0,players.IndexOf(before));
                List<Instance> profiles;
                try{profiles=Core.Instances(prefs.Root);count.Text=profiles.Count+" installierte Prism-Profile";}
                catch{profiles=new List<Instance>();count.Text="Instanzordner nicht lesbar";}
                instances.BeginUpdate();instances.Items.Clear();
                foreach(var p in profiles) {
                    var item=new ListViewItem(new[]{p.Name,p.Version,p.Loader,p.Id}){Tag=p};instances.Items.Add(item);
                    if(p.Id==selected)item.Selected=true;
                }
                if(instances.SelectedItems.Count==0&&instances.Items.Count>0)instances.Items[0].Selected=true;
                instances.EndUpdate();
                paths.Text=(Core.ValidPrism(prefs.Prism)?"Prism erkannt":"Prism nicht gefunden")+"  |  Daten: "+prefs.Root;
                openPrism.Enabled=Core.ValidPrism(prefs.Prism);
                RenderPlans(profiles);UpdateLaunch();
            } finally {activating=false;}
        }
        Instance SelectedInstance(){return instances.SelectedItems.Count==1?(Instance)instances.SelectedItems[0].Tag:null;}
        void UpdateLaunch() {
            var p=SelectedInstance();bool has=accounts.SelectedItem is string;bool prism=Core.ValidPrism(prefs.Prism);
            launch.Enabled=has&&prism&&p!=null&&tabs.SelectedIndex==0;
            if(!prism) hint.Text="Installiere Prism Launcher oder wähle die vorhandene prismlauncher.exe.";
            else if(!has) hint.Text="In Prism: Konto hinzufügen → Microsoft. Danach hier aktualisieren.";
            else if(tabs.SelectedIndex==1) hint.Text="Web-Pläne sind keine installierten Minecraft-Instanzen. Wähle eine passende Instanz.";
            else if(p==null) hint.Text="Erstelle oder importiere zuerst ein Profil in Prism und aktualisiere NexusCraft.";
            else hint.Text="Bereit: "+p.Name+" | "+p.Version+" | "+p.Loader+"\nPrism prüft das Konto und startet Minecraft.";
        }
        void RunPrism(string id,string player) {
            try {
                if(id==null)Directory.CreateDirectory(prefs.Root);
                Process.Start(Core.StartInfo(prefs.Prism,prefs.Root,id,player));
                hint.Text=id==null?"Prism geöffnet. Dort Microsoft-Konto hinzufügen oder Profile verwalten.":"Start an Prism übergeben. Minecraft-Start und Anmeldung werden dort geprüft.";
            } catch(InvalidOperationException ex) {MessageBox.Show(this,ex.Message,"NexusCraft");RefreshAll();}
            catch {MessageBox.Show(this,"Prism konnte nicht gestartet werden. Prüfe den Programmpfad und die Daten.","NexusCraft");}
        }
        void LaunchSelected(){var p=SelectedInstance();var player=accounts.SelectedItem as string;if(p!=null&&player!=null&&launch.Enabled)RunPrism(p.Id,player);}
        void Import(){
            using(var d=new OpenFileDialog{Title="NexusCraft-Webexport auswählen",Filter="JSON-Datei (*.json)|*.json",CheckFileExists=true}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    var data=Core.Read<WebData>(d.FileName);
                    if(data==null||data.Profiles==null)throw new InvalidDataException();
                    imported=data.Profiles.Where(p=>p!=null&&!String.IsNullOrWhiteSpace(p.Name)).Take(1000).ToList();
                    prefs.Plans=imported;Save();RefreshAll();tabs.SelectedIndex=1;
                }catch{MessageBox.Show(this,"Bitte einen JSON-Webexport aus NexusCraft auswählen.","NexusCraft");}
            }
        }
        bool Matches(WebPlan p,Instance i) {
            return String.Equals(p.Name,i.Name,StringComparison.OrdinalIgnoreCase)&&String.Equals(p.Version,i.Version,StringComparison.OrdinalIgnoreCase)&&String.Equals(p.Loader??"Vanilla",i.Loader,StringComparison.OrdinalIgnoreCase);
        }
        void RenderPlans(List<Instance> profiles){
            plans.Items.Clear();foreach(var p in imported) plans.Items.Add(new ListViewItem(new[]{p.Name,p.Version??"",p.Loader??"Vanilla",profiles.Any(i=>Matches(p,i))?"Installiert":"Nur geplant"}){Tag=p});
        }
        void FindMatch(){
            if(plans.SelectedItems.Count!=1){MessageBox.Show(this,"Wähle zuerst einen Web-Profilplan.");return;}
            var p=(WebPlan)plans.SelectedItems[0].Tag;
            foreach(ListViewItem item in instances.Items) if(Matches(p,(Instance)item.Tag)){tabs.SelectedIndex=0;item.Selected=true;item.EnsureVisible();instances.Focus();return;}
            MessageBox.Show(this,"Keine passende lokale Instanz. Erstelle sie in Prism mit demselben Namen, derselben Version und demselben Loader, dann aktualisiere.","NexusCraft");
        }
    }
    static class Program {
        [STAThread] static void Main() {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Launcher());
        }
    }
}
