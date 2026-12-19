using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Reflection;

[assembly: AssemblyTitle("Shift Four • Установка")]
[assembly: AssemblyProduct("Shift Four для Potato Please")]
[assembly: AssemblyVersion("0.2.4.2")]
internal sealed class Window : Form {
    readonly Color ink=Color.FromArgb(49,39,30),paper=Color.FromArgb(246,239,220),brick=Color.FromArgb(136,47,30),green=Color.FromArgb(60,83,45);
    readonly TextBox path=new TextBox();
    readonly Button browse=new Button(),install=new Button(),disable=new Button();
    readonly Label status=new Label();
    bool busy;
    Label Line(string text,int x,int y,int w,int h,float em,Color color,FontStyle style=FontStyle.Regular){
        var l=new Label{Text=text,ForeColor=color,Font=new Font("Segoe UI",em,style),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
        l.SetBounds(x,y,w,h);Controls.Add(l);return l;
    }
    void Btn(Button b,string title,int x,int y,int w,int h,Color bg,Color fg){
        b.Text=title;b.FlatStyle=FlatStyle.Flat;b.BackColor=bg;b.ForeColor=fg;b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand;b.SetBounds(x,y,w,h);b.Font=new Font("Segoe UI",10,FontStyle.Bold);Controls.Add(b);
    }
    public Window(){
        Text="Shift Four   /   Установщик R2";Font=new Font("Segoe UI",10);BackColor=paper;ForeColor=ink;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(604,464);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        Line("POTATO PLEASE    /    WINDOWS  x64                                      0.2.4   R2",26,15,562,28,10,brick,FontStyle.Bold);
        Line("Смена на четверых",23,43,558,58,25,ink,FontStyle.Bold);
        Line("F8   Пригласить друзей      •      F9   Обновить состав команды",27,102,550,28,11,green,FontStyle.Bold);
        Line("Папка игры в Steam",27,150,544,24,10,ink,FontStyle.Bold);
        path.ReadOnly=true;path.BackColor=Color.White;path.SetBounds(30,182,435,30);Controls.Add(path);
        Btn(browse,"Выбрать…",474,177,102,35,Color.FromArgb(225,213,185),ink);
        Line("Если BepInEx №794 отсутствует, установщик скачает его с builds.bepinex.dev (38,6 МБ). Прежняя версия мода сохранится в папке ShiftFour Backups.",27,222,548,62,10,ink);
        status.SetBounds(29,292,546,82);status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=green;status.UseMnemonic=false;status.AutoEllipsis=true;Controls.Add(status);
        Btn(install,"Установить или обновить",29,389,329,49,brick,Color.White);
        Btn(disable,"Отключить мод",370,389,206,49,Color.FromArgb(225,213,185),ink);
        browse.Click+=(s,e)=>{using(var d=new OpenFileDialog{Title="Выберите PotatoPlease.exe",Filter="Potato Please|PotatoPlease.exe"}){
            if(d.ShowDialog(this)==DialogResult.OK){path.Text=Path.GetDirectoryName(d.FileName);Ready();}
        }};
        install.Click+=(s,e)=>Run(false);disable.Click+=(s,e)=>Run(true);
        FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
        Shown+=(s,e)=>{path.Text=Package.Find();Ready();};
    }
    void Ready(){
        status.ForeColor=green;
        status.Text=path.Text==""?"Выберите PotatoPlease.exe в папке игры.":Package.Playing()?"Игра запущена. Закройте её, когда закончите смену, и нажмите «Установить или обновить».":"Папка найдена. Перед установкой закройте игру. Сохранения не изменяются.";
        install.Enabled=disable.Enabled=path.Text!="";
    }
    async void Run(bool off){
        if(busy)return;
        if(off&&MessageBox.Show(this,"Переместить мод в резервную папку? Загрузчик и другие плагины останутся на месте.","Отключить Shift Four",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        string folder=path.Text;
        busy=true;install.Enabled=disable.Enabled=browse.Enabled=false;
        status.ForeColor=green;status.Text="Проверяю установку…";
        try {
            string result=await Task.Run(()=>Package.Run(folder,off,msg=>Invoke(new Action(()=>status.Text=msg))));
            status.Text=result;
        }catch(Exception e){
            status.ForeColor=brick;
            string msg=e is UnauthorizedAccessException?"Нет доступа для записи в папку. Проверьте права на библиотеку Steam.":e is System.Net.WebException?"Не удалось скачать загрузчик. Проверьте соединение или положите официальный архив №794 рядом с установщиком под именем loader.zip.":e.Message;
            status.Text=msg; if(msg.Length>155 || msg.Contains("\r\n"))MessageBox.Show(this,msg,Text);
        }finally{busy=false;install.Enabled=disable.Enabled=browse.Enabled=true;}
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Window());
    }
}

