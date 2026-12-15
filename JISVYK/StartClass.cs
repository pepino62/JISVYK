using JisResources;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace JISVYK
{

    #region  <<<  Class - StartClass - startovaci trida >>>
    class StartClass
    {
        [STAThread()]
        static void Main(string[] args)
        {
            //? testovaci volani (JISZAL): FieldKeyName TMQ + Frandom = parametry FDA01 / F201 / F224 / FDA01Z v ParamKey
            //args = new string[]
            //{"[{'Name':'StartIdConnection','Value':'JISZAL_WA','Code':'','Typ':'String'}," +
            //"{'Name':'Login','Value':0,'Code':'','Typ':'Int32'}," +
            //"{'Name':'UKEY','Value':'02','Code':'','Typ':'String'}," +
            //"{'Name':'SKEY','Value':'S2','Code':'','Typ':'String'}," +
            //"{'Name':'FieldKeyName','Value':'TMQ','Code':'','Typ':'String'}," +
            //"{'Name':'Frandom','Value':'XXXXXXXXXX','Code':'','Typ':'String'}," +
            //"{'Name':'Externi','Value':2,'Code':'','Typ':'Int32'}]"};

            JisSplash.Zobraz( "VÝKOVKY" );     // startovaci obrazek JIS_START.png (generuje JisResources\Nastroje\JisStart.ps1)

            JisApplication app = new JisApplication() { ShutdownMode = ShutdownMode.OnLastWindowClose };
            try
            {
                Goa.Start( "JIS_C25", 0 );
                // Nastavi podminky prihlaseni programu - bude pouzito args (externi volani) nebo soubor {pathExe}jisconfig.json
                Goa.ProjectBind = new ProjectBind( args );
                if (!string.IsNullOrEmpty( Goa.SetSource( Goa.StartIdConnection ) )) // nastavi provider, database, ....
                {
                    app.Run( new StartWindow() );
                }
                else
                {
                    if (!Goa.IsLoad)
                        app.Shutdown();
                    MessageBox.Show( $"Nepodařilo se spustit program\nMožný důvod:\nChyba datového připojení", "CHYBA SPUŠTĚNÍ PROGRAMU", MessageBoxButton.OK, MessageBoxImage.Error );
                }
            }
            catch (Exception ex)
            {
                if (!Goa.IsLoad)
                    app.Shutdown();
                MessageBox.Show( $"{ex.Message}\n\n{ex.Source}\n\n{ex.StackTrace}", " StartClass - CHYBA PROGRAMU", MessageBoxButton.OK, MessageBoxImage.Error );
            }
        }
    }
    #endregion

    #region <<< Class StartWindow - hlavni okno >>>
    class StartWindow : JisWindow
    {
        public StartWindow()
        {
            try
            {
                jisBackground = new SolidColorBrush( Color.FromRgb( 92, 84, 70 ) );  // hneda - kovarna (i JIS_START.png)
                Icon = Goa.JisBitmapImage( "JIS_yellow.ICO" );

                Name = Goa.AppName;                           // nutne napr. pro ulozeni velikosti a polohy
                if (Debugger.IsAttached)
                    Title = $"VÝKOVKY - ({Goa.AppName} ver:{Goa.Version} - {new FileInfo( Assembly.GetExecutingAssembly().Location ).LastWriteTime} - {Goa.StartIdConnection}) ";
                else
                    Title = $"VÝKOVKY  ( ver: {Goa.Version} - {Goa.StartIdConnection} ) ";
                SpravaForms.SetForm( "read", this, "" );    // nacte polohu a velikost formulare
                SizeToContent = SizeToContent.Manual;
                JisSingleVisible = true;                    // zapina/vypina viditelnost buttonu Single/Multiple instance programu

                SetBlur( 125 );
                Closing += JisWindow_Closing;               // zkontroluje rozpracovanost oken, zavola pripadne close metody a ulozi polohu okna
                Deactivated += JisWindow_Deactivated;       // ulozi pozici okna v okamziku deaktivace (externi proces muze byt ukoncen process.kill())
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: " StartWindow " );
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed( e );
            Application.Current.Shutdown();
        }
    }
    #endregion


    #region <<< Class ProjectBind - static object projektu  >>>
    public class ProjectBind : ProjectBasic
    {
        public ProjectBind(string[] args) : base( args ) { }

        Controls.Vykovek vykovek;

        public override void InitMethod()
        {
            SolidColorBrush brush = (SolidColorBrush)new BrushConverter().ConvertFromString( "#F5F4F0" );   // VFP BackColor RGB(245,244,240)
            vykovek = new Controls.Vykovek();
            AddPage( vykovek, "  Výkovek  ", _backColor: brush );
        }

        // okno s odemcenym zamkem: jiny vykovek se nacte do bezicIho okna; rozpracovany (neulozeny) vykovek se neprepise
        public override int LzePrevzitParametry(List<JisParametr> parametry)
        {
            if (vykovek == null || !parametry.Any( p => new[] { "FDA01", "F201", "F224", "FDA01Z", "FHRUB" }.Contains( (p.Name ?? "").ToUpper() ) ))
                return JisPredaniParametru.Neumi;
            return vykovek.MaNeulozeneZmeny ? JisPredaniParametru.Obsazeno : JisPredaniParametru.Prevzato;
        }

        public override void PrevzitParametry(List<JisParametr> parametry) => vykovek?.NacistZParametru();
    }
    #endregion
}
