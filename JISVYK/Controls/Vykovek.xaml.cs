using JISVYK.VykovekUtility;
using JisResources;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace JISVYK.Controls
{
    /// <summary>
    /// Vykovek - vytvareni vykovku a nacrt vykovku (VFP formular VME19)
    /// <br>parametry volani (TMQ / Parameters.json): F201 BC, F224 vykres, FDA01 provedeni, FDA01Z predloha ze zasobniku</br>
    /// <br>krok 1: jen prohlidka (zahlavi, udaje, mrizka modulu, nacrt)</br>
    /// </summary>
    public partial class Vykovek : JisUserControl
    {
        readonly VykovekBind pageBase;

        public Vykovek()
        {
            pageBase = new VykovekBind();

            InitializeComponent();
            DataContext = pageBase;
            pageBase.ReadControls( this );
            pageBase.Stranka = this;
        }

        public override void JisRefresh_Page()
        {
            if (Goa.IsInit( Name ) && (pageBase.Status == EStatus.start || pageBase.Status == EStatus.fill))
                JisReloaded_Page();
        }

        public override void JisUnloaded_Page()
        {
        }

        public override void JisReloaded_Page(bool _resetColums = false)
        {
            try
            {
                using (new WaitCursor())
                {
                    pageBase.CreateDataBind();
                    pageBase.SetStatus( EStatus.view );
                }
            }
            catch (Exception ex)
            {
                Msg.Err( ex, $"{pageBase.PageName} - JisReloaded_Page" );
            }
        }

        public override void JisRefresh_Data()
        {
            using (new WaitCursor())
                pageBase.Nacist();
        }

        /// <summary> okno s odemcenym zamkem: nove parametry volani - nacte jiny vykovek do bezicIho okna </summary>
        internal void NacistZParametru()
        {
            pageBase.F201 = pageBase.F224 = pageBase.FDA01 = pageBase.FDA01Z = "";
            pageBase.ReadParameters();
            using (new WaitCursor())
                pageBase.Nacist();
            pageBase.SetActivePage( Name );
        }

        #region <<< Zobrazeni >>>

        /// <summary> po nacteni: mrizka modulu a nacrt </summary>
        internal void Zobrazit()
        {
            NaplnMrizku();
            posledniZvetseni = 0;
            Prekreslit();
        }

        /// <summary>
        /// mrizka modulu (VFP tmw): prvni sloupec popis, dalsi sloupce moduly v poradi FSort
        /// </summary>
        void NaplnMrizku()
        {
            MrizkaModulu.Columns.Clear();
            var radky = pageBase.Radky;
            MrizkaModulu.ItemsSource = null;
            if (radky == null || radky.Count == 0)
                return;
            MrizkaModulu.Columns.Add( new DataGridTextColumn
            {
                Header = "",
                Binding = new Binding( nameof( RadekMrizky.Popis ) ),
                FontWeight = FontWeights.SemiBold
            } );
            int pocet = radky[ 0 ].Hodnoty.Count;
            var vpravo = new Style( typeof( TextBlock ) );
            vpravo.Setters.Add( new Setter( TextBlock.TextAlignmentProperty, TextAlignment.Right ) );
            vpravo.Setters.Add( new Setter( TextBlock.PaddingProperty, new Thickness( 6, 0, 4, 0 ) ) );
            for (int i = 0; i < pocet; i++)
            {
                Modul m = pageBase.Data.Moduly[ i ];
                MrizkaModulu.Columns.Add( new DataGridTextColumn
                {
                    Header = (m.FOzn ?? "").Trim().Length > 0 ? m.FOzn.Trim() : m.FNakovek ? $"nák. {i + 1}" : $"{i + 1}  {m.FDD01}",   // oznaceni z nacrtu (N, D1, D2 ...)
                    Binding = new Binding( $"{nameof( RadekMrizky.Hodnoty )}[{i}]" ),
                    ElementStyle = vpravo,
                    MinWidth = 60
                } );
            }
            MrizkaModulu.ItemsSource = radky;
        }

        // barvy radku jako VFP grid tmw (DynamicForeColor podle f0): 1 ciste modre, 2 kovane cervene, 3 / 4 RGB(128,0,64)
        static readonly Brush BarvaCiste = Brushes.Blue;
        static readonly Brush BarvaKovane = Brushes.Red;
        static readonly Brush BarvaOstatni = new SolidColorBrush( Color.FromRgb( 128, 0, 64 ) );

        private void MrizkaModulu_LoadingRow(object sender, DataGridRowEventArgs e)
        {
            if (e.Row.Item is RadekMrizky r)
                e.Row.Foreground = r.Skupina == "1" ? BarvaCiste : r.Skupina == "2" ? BarvaKovane : BarvaOstatni;
        }

        /// <summary>
        /// vykresli nacrt do obrazku v rozliseni podle velikosti plochy (rozvrzeni vzdy 800 x 500 jako VFP _CANVASV)
        /// </summary>
        internal void Prekreslit()
        {
            var v = pageBase.Data;
            if (v == null || v.Moduly.Count == 0)
            {
                Obraz.Source = null;
                return;
            }
            const double sirka = 800, vyska = 500;
            double dpi = VisualTreeHelper.GetDpi( this ).DpiScaleX;
            double w = Math.Max( 100, Plocha.ActualWidth - 10 ), h = Math.Max( 60, Plocha.ActualHeight - 10 );
            double zvetseni = Math.Min( w / sirka, h / vyska );
            zvetseni = Math.Max( 1.0, Math.Round( zvetseni * dpi * 4 ) / 4 );     // kroky po 0.25 - pri malych zmenach okna se znovu nekresli
            if (Obraz.Source != null && Math.Abs( zvetseni - posledniZvetseni ) < 0.01)
                return;
            posledniZvetseni = zvetseni;

            Obraz.Source = pageBase.VykresliNacrt( zvetseni );
            double meritko = Math.Min( w / sirka, h / vyska );
            Obraz.Width = sirka * meritko;
            Obraz.Height = vyska * meritko;
        }
        double posledniZvetseni;

        private void Plocha_SizeChanged(object sender, SizeChangedEventArgs e) => Prekreslit();

        #endregion

        private void Obnovit_Click(object sender, RoutedEventArgs e) => JisRefresh_Data();

        private void TestNacist_Click(object sender, RoutedEventArgs e)
        {
            pageBase.FDA01 = pageBase.TestFDA01.Trim();
            pageBase.F201 = pageBase.TestF201.Trim();
            pageBase.F224 = pageBase.TestF224.Trim();
            pageBase.FDA01Z = pageBase.TestFDA01Z.Trim();
            using (new WaitCursor())
                pageBase.Nacist();
        }
    }


    /// <summary> radek panelu udaju vykovku </summary>
    public class UdajVykovku
    {
        public string Popis { get; set; } = "";
        public string Hodnota { get; set; } = "";
        public Brush Barva { get; set; } = Brushes.Black;
        public FontWeight Vaha { get; set; } = FontWeights.Normal;
    }


    #region <<<  VykovekBind - data stranky  >>>
    public class VykovekBind : DataBindBasic
    {
        public VykovekBind() : base() { }

        public Vykovek Stranka { get; set; }

        // parametry volani (VFP VME19_00xCALL -> tmq)
        public string F201 { get; set; } = "";
        public string F224 { get; set; } = "";
        public string FDA01 { get; set; } = "";
        public string FDA01Z { get; set; } = "";

        /// <summary> nacteny vykovek </summary>
        public VykovekUtility.Vykovek Data { get; private set; }
        /// <summary> radky mrizky modulu </summary>
        public List<RadekMrizky> Radky { get; private set; }

        // --- zahlavi ---
        string _Nadpis = "VÝKOVEK", _Provedeni = "", _Zakazka = "", _Bc = "", _Vykres = "", _Zakaznik = "", _Stav = "";
        public string Nadpis { get => _Nadpis; set => SetField( ref _Nadpis, value ); }
        public string Provedeni { get => _Provedeni; set => SetField( ref _Provedeni, value ); }
        public string Zakazka { get => _Zakazka; set => SetField( ref _Zakazka, value ); }
        public string Bc { get => _Bc; set => SetField( ref _Bc, value ); }
        public string Vykres { get => _Vykres; set => SetField( ref _Vykres, value ); }
        public string Zakaznik { get => _Zakaznik; set => SetField( ref _Zakaznik, value ); }
        public string Stav { get => _Stav; set => SetField( ref _Stav, value ); }

        /// <summary> panel udaju vykovku (tvar, norma, tolerance, delky, hmotnosti ...) </summary>
        public ObservableCollection<UdajVykovku> Udaje { get; } = new ObservableCollection<UdajVykovku>();

        // --- test panel (samostatne spusteni nebo ladeni) ---
        public Visibility TestVisibility => Goa.Externi == 0 || Debugger.IsAttached ? Visibility.Visible : Visibility.Collapsed;
        public string TestFDA01 { get; set; } = "";
        public string TestF201 { get; set; } = "";
        public string TestF224 { get; set; } = "";
        public string TestFDA01Z { get; set; } = "";

        public void CreateDataBind()
        {
            ParamClear();
            ParamAdd( () => F201, "" );
            ParamAdd( () => F224, "" );
            ParamAdd( () => FDA01, "" );
            ParamAdd( () => FDA01Z, "" );
            ReadParameters();    // parametry volani (TMQ) nebo ulozene z posledniho spusteni

            TestFDA01 = FDA01;
            TestF201 = F201;
            TestF224 = F224;
            TestFDA01Z = FDA01Z;
            MultiPropertyChanged( nameof( TestFDA01 ), nameof( TestF201 ), nameof( TestF224 ), nameof( TestFDA01Z ) );
            Nacist();
        }

        /// <summary> nacte vykovek podle parametru (VFP VME19 Init) </summary>
        public void Nacist()
        {
            try
            {
                F201 = (F201 ?? "").Trim();
                F224 = (F224 ?? "").Trim();
                FDA01 = (FDA01 ?? "").Trim();
                FDA01Z = (FDA01Z ?? "").Trim();
                Stav = "";
                Data = VykovekUtility.Vykovek.Nacti( F201, F224, FDA01, FDA01Z );
                if (Data != null)
                    PripravNacrt();
                Radky = Data?.RadkyMrizky();
                Zahlavi();
                NaplnUdaje();
                if (Data != null && Data.Hlavicka.F224.Length == 0)
                    Stav = "Výkovek nenalezen (zadejte provedení FDA01, BČ F201 nebo výkres F224).";
                Stranka?.Zobrazit();
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Vykovek - Nacist" );
            }
        }

        void Zahlavi()
        {
            var h = Data?.Hlavicka ?? new HlavickaVykovku();
            // VFP VME19 Init: caption 'VÝKOVEK' pri oprave, jinak 'VYTVÁŘENÍ VÝKOVKU'
            bool oprava = h.FDA01.Length > 0 || FDA01Z.Length > 0;
            Nadpis = oprava ? "VÝKOVEK" : "VYTVÁŘENÍ VÝKOVKU";
            Provedeni = h.FDA01.Length == 0 ? (FDA01Z.Length > 0 ? $"nové provedení podle {FDA01Z}" : "nové provedení")
                : $"provedení {h.F213}   ({h.FDA01})" + (h.FD2 == "P" ? "   - přiřazeno k BČ" : "");
            Zakazka = h.F102.Length == 0 ? "" : $"{h.F102}   {h.F105}";
            Bc = h.F201.Length == 0 ? "" : $"{h.F202}   ({h.F201})" + (h.F204 != 0 ? $"   {h.F204} ks" : "");
            Vykres = h.F802.Length == 0 ? "" : $"{h.F802}   {h.F803}   {h.F804}".TrimEnd();
            Zakaznik = h.FNazev.Length == 0 ? "" : $"{h.FNazev}   {h.FMisto}".TrimEnd();
        }

        static readonly Brush BarvaCiste = Brushes.Blue;
        static readonly Brush BarvaKovane = Brushes.Red;

        /// <summary> panel udaju (VFP VME19 - textova pole tmx) </summary>
        void NaplnUdaje()
        {
            Udaje.Clear();
            if (Data == null)
                return;
            var x = Data.Tmx;
            void U(string popis, string hodnota, Brush barva = null, bool nadpis = false)
            {
                if (!nadpis && string.IsNullOrWhiteSpace( hodnota ))
                    return;
                Udaje.Add( new UdajVykovku { Popis = popis, Hodnota = hodnota ?? "", Barva = barva ?? Brushes.Black, Vaha = nadpis ? FontWeights.Bold : FontWeights.Normal } );
            }
            string Tol(int prid, double tp, double tm) => prid == 0 && tp == 0 && tm == 0 ? "" : $"přídavek {prid}   +{Vfp.Str( tp )} / -{Vfp.Str( tm )}";

            U( "Zatřídění", x.FDF01.Length == 0 ? "" : $"{x.FDF01}  {x.FDF05}".TrimEnd() );
            U( "Tvar", x.FDE01.Length == 0 ? "" : $"{x.FDE01}  {x.FTypText2}".TrimEnd() );
            U( "Osa", x.FOsa == "V" ? "vodorovná" : x.FOsa == "S" ? "svislá" : x.FOsa );
            U( "Norma", x.FDH02.Length == 0 ? "" : $"{x.FDH02}  {x.FDH03}".TrimEnd() );
            U( "Tolerance", Tol( x.FXPrid, x.FXTolP, x.FXTolM ) );
            U( "Tolerance díry", Tol( x.FXPrid_D, x.FXTolP_D, x.FXTolM_D ) );
            if (x.FDF01 == "05")
            {
                U( "Matrice č. 1", x.FDA52 );
                U( "Matrice č. 2", x.FDA53 );
            }
            U( "Délka čistá", x.F40C == 0 ? "" : $"{x.F40C}", BarvaCiste );
            U( "Délka kovaná", x.F40K == 0 ? "" : $"{x.F40K}   +{x.F40TP} / -{x.F40TM}", BarvaKovane );
            U( "Hmotnost výp.", x.F1926 == 0 ? "" : $"{x.F1926} kg" );
            U( "Hmotnost kov.", x.F1927 == 0 ? "" : $"{x.F1927} kg", BarvaKovane );
            U( "Hmotnost spotř.", x.F1928 == 0 ? "" : $"{x.F1928} kg" );
            U( "Hmotnost nák.", x.F1929 == 0 ? "" : $"{x.F1929} kg" );
            U( "PTZ (postup)", x.FPtzText );
            U( "PTZ", x.F1826 == 0 ? "" : $"{x.F1826}" );
            U( "Nákovky (postup)", x.FNakText );
            U( "Jako vícekus", x.F1829 == "A" ? "Ano" : x.F1829 == "N" ? "Ne" : x.F1829 );
            U( "Moduly", Data.Moduly.Count == 0 ? "" : $"{Data.Moduly.Count( m => !m.FNakovek )}   nákovky {Data.Moduly.Count( m => m.FNakovek )}" );
            // DDA.FDA30 / FDA31 nejsou autor a datum zmeny (hodnoty '0T', '90', rok 2094) - nezobrazuji se
        }

        #region <<< Nacrt >>>

        /// <summary> generator nacrtu - jedna instance na formular, drzi stav mezi volanimi jako VFP objekt NCanvas </summary>
        readonly Kresleni.VykovekNacrt generator = new Kresleni.VykovekNacrt();
        readonly Kresleni.VykovekKresleni kresleni = new Kresleni.VykovekKresleni();
        /// <summary> prvky nacrtu (VFP Tmg) </summary>
        List<Kresleni.Prvek> prvky;

        /// <summary>
        /// generator nacrtu po nacteni (VFP NCanvas.DataPrepV) - pracuje nad kopiemi modulu (VFP Moduly z tmv),
        /// oznaceni modulu FOzn se prenese zpet (VFP tmv.fozn)
        /// </summary>
        void PripravNacrt()
        {
            prvky = null;
            if (Data.Moduly.Count == 0)
                return;
            List<Modul> kopie = Data.Moduly.Select( m => m.Kopie() ).ToList();
            prvky = generator.Vytvor( kopie, Data.CelkR );
            for (int i = 0; i < kopie.Count; i++)
                Data.Moduly[ i ].FOzn = kopie[ i ].FOzn;
        }

        /// <summary> obrazek nacrtu 800 x 500 v zadanem zvetseni (VFP NCanvas.BeforeDraw) </summary>
        public System.Windows.Media.Imaging.BitmapSource VykresliNacrt(double zvetseni)
        {
            if (prvky == null || prvky.Count == 0)
                return null;
            using (System.Drawing.Bitmap bmp = kresleni.Vykresli( generator, prvky, zvetseni ))
                return NaBitmapSource( bmp );
        }

        static System.Windows.Media.Imaging.BitmapSource NaBitmapSource(System.Drawing.Bitmap bmp)
        {
            using (var ms = new System.IO.MemoryStream())
            {
                bmp.Save( ms, System.Drawing.Imaging.ImageFormat.Png );
                ms.Position = 0;
                var bi = new System.Windows.Media.Imaging.BitmapImage();
                bi.BeginInit();
                bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bi.StreamSource = ms;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
        }

        #endregion
    }
    #endregion
}
