using JISVYK.VykovekUtility;
using JisResources;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace JISVYK.Controls
{
    /// <summary>
    /// Vykovek - vytvareni vykovku a nacrt vykovku (VFP formular VME19)
    /// <br>parametry volani (TMQ / Parameters.json): F201 BC, F224 vykres, FDA01 provedeni, FDA01Z predloha ze zasobniku</br>
    /// <br>krok 2+3: editace modulu, nakovku a udaju vykovku s vypocty (v pameti, ulozeni = krok 4)</br>
    /// </summary>
    public partial class Vykovek : JisUserControl
    {
        readonly VykovekBind pageBase;
        /// <summary> plneni ovladacu z dat - udalosti zmen se ignoruji </summary>
        bool plnim;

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

        /// <summary> VFP VME19_REREAD - nacte posledni ulozeny stav </summary>
        public override void JisRefresh_Data()
        {
            if (MaNeulozeneZmeny && !Msg.YesNo( "Výkovek má neuložené změny.\nZahodit změny a načíst výkovek znovu z databáze ?", "Obnovit výkovek" ))
                return;
            using (new WaitCursor())
                pageBase.Nacist();
        }

        /// <summary> okno s odemcenym zamkem: nove parametry volani - nacte jiny vykovek do bezicIho okna </summary>
        internal void NacistZParametru()
        {
            pageBase.F201 = pageBase.F224 = pageBase.FDA01 = pageBase.FDA01Z = pageBase.FHRUB = "";
            pageBase.ReadParameters();
            using (new WaitCursor())
                pageBase.Nacist();
            pageBase.SetActivePage( Name );
        }

        /// <summary> vykovek ma neulozene zmeny </summary>
        internal bool MaNeulozeneZmeny => pageBase.Data?.Zmeneno == true;

        Window Okno => Window.GetWindow( this );

        #region <<< Zobrazeni >>>

        /// <summary> po nacteni / zmene: panel udaju, mrizka modulu, nacrt, tlacitka </summary>
        internal void Zobrazit()
        {
            var v = pageBase.Data;
            if (pageBase.RezimZabiracek && v == null)
                pageBase.RezimZabiracek = false;
            if (pageBase.RezimZabiracek && v.AktualniZabiracka == null)
                v.NovaZabiracka();
            NaplnPanel();
            NaplnMrizku();
            NaplnZabiracky();
            posledniZvetseni = 0;
            Prekreslit();
            Tlacitka();
        }

        /// <summary> panel udaju (VFP VME19_CNT003 - CNT014) </summary>
        void NaplnPanel()
        {
            var v = pageBase.Data;
            plnim = true;
            try
            {
                PanelUdaju.IsEnabled = v != null;
                if (v == null)
                    return;
                var x = v.Tmx;
                CboZatrideni.ItemsSource = VykovekUtility.Vykovek.SeznamZatrideni();
                CboZatrideni.SelectedValue = x.FDF01;
                TxtTyp.Text = x.FDE01.Length == 0 ? "" : $"{x.FDE01}  {x.FTypText2}".Trim();
                CboNorma.ItemsSource = v.Normy( pageBase.Hrubovaci );
                CboNorma.SelectedValue = x.FDH02;
                CboNorma.IsEnabled = v.LzeNorma;
                TxtPostup.Text = $"nákovky {Ano( x.FNakText )}    PTZ {Ano( x.FPtzText )}";
                CboPtz.ItemsSource = VykovekUtility.Vykovek.PtzVolby();
                CboPtz.SelectedValue = x.FIsPtz;
                TxtF1826.Text = Cislo( x.F1826 );
                TxtF1826.IsEnabled = v.LzePtzRucne;
                CboVicekus.ItemsSource = VykovekUtility.Vykovek.AnoNe();
                CboVicekus.SelectedValue = x.F1829;
                CboVicekus.IsEnabled = v.LzeVicekus;
                ChkTolRucne.IsChecked = x.FXRucne == 1;
                ChkTolRucne.IsEnabled = v.LzeTolerance;
                bool tol = x.FXRucne == 1;
                TxtPrid.Text = Cislo( x.FXPrid );
                TxtTolP.Text = Cislo( x.FXTolP, true );
                TxtTolM.Text = Cislo( x.FXTolM, true );
                TxtPridD.Text = Cislo( x.FXPrid_D );
                TxtTolPD.Text = Cislo( x.FXTolP_D, true );
                TxtTolMD.Text = Cislo( x.FXTolM_D, true );
                foreach (var t in new[] { TxtPrid, TxtTolP, TxtTolM, TxtPridD, TxtTolPD, TxtTolMD })
                    t.IsEnabled = tol;
                LblDelkaC.Text = x.FOsa == "S" ? "H čistá" : "Délka čistá";
                TxtF40C.Text = Cislo( x.F40C );
                TxtF40K.Text = Cislo( x.F40K );
                TxtF40TP.Text = Cislo( x.F40TP );
                TxtF40TM.Text = Cislo( x.F40TM );
                TxtF40TP.IsEnabled = TxtF40TM.IsEnabled = x.FDH02.Length > 0;
                Visibility mat = x.FDF01 == "05" ? Visibility.Visible : Visibility.Collapsed;
                LblMatrice1.Visibility = TxtMatrice1.Visibility = LblMatrice2.Visibility = TxtMatrice2.Visibility = mat;
                TxtMatrice1.Text = x.FDA52;
                TxtMatrice2.Text = x.FDA53;
                TxtF1926.Text = Cislo( x.F1926 );
                TxtF1927.Text = Cislo( x.F1927 );
                TxtF1928.Text = Cislo( x.F1928 );
                TxtF1929.Text = Cislo( x.F1929 );
                TxtF1926.IsEnabled = x.FDH02.Length > 0;
                TxtF1927.IsEnabled = TxtF1928.IsEnabled = TxtF1929.IsEnabled = v.LzeHmotnosti;
                TxtModuly.Text = v.Moduly.Count == 0 ? "" : $"moduly {v.PocetModulu} z {x.FPocMod}    nákovky {v.PocetNakovku} z {x.FPocNak}";
            }
            finally
            {
                plnim = false;
            }
        }

        static string Ano(string s) => string.IsNullOrWhiteSpace( s ) ? "–" : s.Trim();
        static string Cislo(double x, bool desetinne = false) => DialogPrvky.Format( x, desetinne );

        /// <summary> dostupnost tlacitek (VFP VME19_CNT002 / CNT006 fvisible) </summary>
        void Tlacitka()
        {
            var v = pageBase.Data;
            bool je = v != null;
            Modul vyb = VybranyModul;
            BtnNakVlevo.IsEnabled = je && v.LzeNakovekVlevo;
            BtnNakVpravo.IsEnabled = je && v.LzeNakovekVpravo;
            BtnPridat.IsEnabled = je && v.LzePridatModul;
            BtnVlozit.IsEnabled = je && v.LzeVlozitModul && vyb != null;
            BtnOpravit.IsEnabled = je && vyb != null;
            BtnSmazat.IsEnabled = je && v.LzeSmazatModul && vyb != null;
            BtnVypocet.IsEnabled = je && v.LzeVypocet;
            BtnSmazatVse.IsEnabled = je && v.Moduly.Count > 0;
            BtnUlozit.IsEnabled = je && v.Hlavicka.F224.Length > 0;
            BtnTisk.IsEnabled = je && v.Hlavicka.F224.Length > 0;
            BtnNacrtNakovku.IsEnabled = je && v.Hlavicka.F224.Length > 0;
            // VFP menu VME19_03 160 "Pokračovat do hrubovacího náčrtu" - cond tmq.FHrub
            BtnHrubNacrt.IsEnabled = je && v.Hlavicka.F224.Length > 0 && v.Moduly.Count > 0;

            // rezim zabiracky (VFP tmq.frezzab): skryje moduly, udaje a mrizku (VFP CNT002, CNT003, CNT006, GRD001)
            bool rezim = pageBase.RezimZabiracek;
            BtnZabiracky.IsChecked = rezim;
            BtnZabiracky.IsEnabled = je && (rezim || v.LzeZabiracky);
            foreach (UIElement c in Lista.Children)
                if (c != BtnZabiracky)
                    c.Visibility = rezim || (c == BtnHrubNacrt && !pageBase.Hrubovaci) ? Visibility.Collapsed : Visibility.Visible;
            MrizkaModulu.Visibility = rezim ? Visibility.Collapsed : Visibility.Visible;
            PanelUdajuScroll.Visibility = rezim ? Visibility.Collapsed : Visibility.Visible;
            PanelZabiracek.Visibility = rezim ? Visibility.Visible : Visibility.Collapsed;
            PasZabiracek.Visibility = rezim ? Visibility.Visible : Visibility.Collapsed;
            pageBase.ObnovitStav();
        }

        /// <summary> moduly v poradi sloupcu mrizky </summary>
        readonly List<Modul> sloupceModulu = new List<Modul>();

        /// <summary>
        /// mrizka modulu (VFP tmw): prvni sloupec popis, dalsi sloupce moduly v poradi FSort
        /// </summary>
        void NaplnMrizku()
        {
            string klic = VybranyModul?.FKey;
            string pole = (MrizkaModulu.CurrentCell.Item as RadekMrizky)?.Pole;
            MrizkaModulu.Columns.Clear();
            sloupceModulu.Clear();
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
            var vpravo = new Style( typeof( TextBlock ) );
            vpravo.Setters.Add( new Setter( TextBlock.TextAlignmentProperty, TextAlignment.Right ) );
            vpravo.Setters.Add( new Setter( TextBlock.PaddingProperty, new Thickness( 6, 0, 4, 0 ) ) );
            for (int i = 0; i < pageBase.Data.Moduly.Count; i++)
            {
                Modul m = pageBase.Data.Moduly[ i ];
                sloupceModulu.Add( m );
                MrizkaModulu.Columns.Add( new DataGridTextColumn
                {
                    Header = (m.FOzn ?? "").Trim().Length > 0 ? m.FOzn.Trim() : m.FNakovek ? $"nák. {i + 1}" : $"{i + 1}  {m.FDD01}",   // oznaceni z nacrtu (N, D1, D2 ...)
                    Binding = new Binding( $"{nameof( RadekMrizky.Hodnoty )}[{i}]" ),
                    ElementStyle = vpravo,
                    MinWidth = 60
                } );
            }
            MrizkaModulu.ItemsSource = radky;
            // vyber zustava na stejnem modulu (napr. po oprave)
            int s = klic == null ? -1 : sloupceModulu.FindIndex( m => m.FKey == klic );
            if (s >= 0)
            {
                var r = radky.FirstOrDefault( x => x.Pole == pole ) ?? radky[ 0 ];
                MrizkaModulu.CurrentCell = new DataGridCellInfo( r, MrizkaModulu.Columns[ s + 1 ] );
                MrizkaModulu.SelectedCells.Clear();
                MrizkaModulu.SelectedCells.Add( MrizkaModulu.CurrentCell );
            }
        }

        /// <summary> modul vybraneho sloupce mrizky (VFP grid ActiveColumn -> tmw fkey) </summary>
        Modul VybranyModul
        {
            get
            {
                var col = MrizkaModulu.CurrentCell.Column;
                int i = col == null ? -1 : MrizkaModulu.Columns.IndexOf( col ) - 1;
                return i >= 0 && i < sloupceModulu.Count ? sloupceModulu[ i ] : null;
            }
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

        /// <summary> VFP VME19_MODUL_HIGLIGHT - vybrany modul se v nacrtu zvyrazni </summary>
        private void MrizkaModulu_SelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
        {
            string klic = VybranyModul?.FKey ?? "";
            if (klic != pageBase.ZvyraznenyKlic)
            {
                pageBase.ZvyraznenyKlic = klic;
                pageBase.PripravNacrt();
                posledniZvetseni = 0;
                Prekreslit();
            }
            Tlacitka();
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
            double pas = pageBase.RezimZabiracek ? PasZabiracek.Height : 0;      // pas zabiracky pod nacrtem (stejne meritko)
            double dpi = VisualTreeHelper.GetDpi( this ).DpiScaleX;
            double w = Math.Max( 100, Plocha.ActualWidth - 10 ), h = Math.Max( 60, Plocha.ActualHeight - 10 );
            double meritko = Math.Min( w / sirka, h / (vyska + pas) );
            Obraz.Width = sirka * meritko;
            Obraz.Height = vyska * meritko;
            MeritkoPasu.ScaleX = MeritkoPasu.ScaleY = meritko;
            double zvetseni = Math.Max( 1.0, Math.Round( meritko * dpi * 4 ) / 4 );     // kroky po 0.25 - pri malych zmenach okna se znovu nekresli
            if (Obraz.Source != null && Math.Abs( zvetseni - posledniZvetseni ) < 0.01)
                return;
            posledniZvetseni = zvetseni;
            Obraz.Source = pageBase.VykresliNacrt( zvetseni );
        }
        double posledniZvetseni;

        private void Plocha_SizeChanged(object sender, SizeChangedEventArgs e) => Prekreslit();

        #endregion

        #region <<< Udaje vykovku >>>

        /// <summary> po kazde zmene: prepocet nacrtu a mrizky, zobrazeni </summary>
        void PoZmene()
        {
            pageBase.PoZmeneDat();
            Zobrazit();
        }

        private void Zatrideni_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            string fdf01 = CboZatrideni.SelectedValue as string ?? "";
            if (!pageBase.Data.ZmenZatrideni( fdf01 ))
            {
                plnim = true;
                CboZatrideni.SelectedValue = pageBase.Data.Tmx.FDF01;     // zmena odmitnuta
                plnim = false;
                return;
            }
            PoZmene();
        }

        private void Norma_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            using (new WaitCursor())
                pageBase.Data.ZmenNormu( CboNorma.SelectedValue as string ?? "" );
            PoZmene();
        }

        private void Ptz_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            using (new WaitCursor())
                pageBase.Data.ZmenPtz( CboPtz.SelectedValue as string ?? "" );
            PoZmene();
        }

        private void Vicekus_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            using (new WaitCursor())
                pageBase.Data.ZmenVicekus( CboVicekus.SelectedValue as string ?? "" );
            PoZmene();
        }

        /// <summary> VFP VME19_VALID_TOLRUCNE - povoli / zakaze rucni tolerance </summary>
        private void TolRucne_Click(object sender, RoutedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            pageBase.Data.Tmx.FXRucne = ChkTolRucne.IsChecked == true ? 1 : 0;
            pageBase.Data.Zmeneno = true;
            NaplnPanel();
            pageBase.ObnovitStav();
        }

        /// <summary> rucne zadane hodnoty panelu (tolerance, PTZ, delkova tolerance, matrice, hmotnosti) - VFP jen zapis do tmx </summary>
        private void Udaj_LostFocus(object sender, RoutedEventArgs e)
        {
            if (plnim || pageBase.Data == null || !(sender is TextBox t))
                return;
            var x = pageBase.Data.Tmx;
            string pole = t.Tag as string ?? "";
            double d = DialogPrvky.Hodnota( t );
            int n = Vfp.N( d );
            bool zmena = true;
            switch (pole)
            {
                case "F1826": zmena = x.F1826 != n; x.F1826 = n; break;
                case "FXPrid": zmena = x.FXPrid != n; x.FXPrid = n; break;
                case "FXTolP": zmena = x.FXTolP != Vfp.Round( d, 1 ); x.FXTolP = Vfp.Round( d, 1 ); break;
                case "FXTolM": zmena = x.FXTolM != Vfp.Round( d, 1 ); x.FXTolM = Vfp.Round( d, 1 ); break;
                case "FXPrid_D": zmena = x.FXPrid_D != n; x.FXPrid_D = n; break;
                case "FXTolP_D": zmena = x.FXTolP_D != Vfp.Round( d, 1 ); x.FXTolP_D = Vfp.Round( d, 1 ); break;
                case "FXTolM_D": zmena = x.FXTolM_D != Vfp.Round( d, 1 ); x.FXTolM_D = Vfp.Round( d, 1 ); break;
                case "F40TP": zmena = x.F40TP != n; x.F40TP = n; break;
                case "F40TM": zmena = x.F40TM != n; x.F40TM = n; break;
                case "F1926": zmena = x.F1926 != n; x.F1926 = n; break;
                case "F1927": zmena = x.F1927 != n; x.F1927 = n; break;
                case "F1928": zmena = x.F1928 != n; x.F1928 = n; break;
                case "F1929": zmena = x.F1929 != n; x.F1929 = n; break;
                case "FDA52": zmena = x.FDA52 != t.Text.Trim(); x.FDA52 = t.Text.Trim(); break;
                case "FDA53": zmena = x.FDA53 != t.Text.Trim(); x.FDA53 = t.Text.Trim(); break;
                default: zmena = false; break;
            }
            if (!zmena)
                return;
            pageBase.Data.Zmeneno = true;
            if (pole == "F40TP" || pole == "F40TM")
                PoZmene();          // celkova delkova tolerance je v nacrtu (kota delky)
            else
            {
                NaplnPanel();
                pageBase.ObnovitStav();
            }
        }

        #endregion

        #region <<< Moduly (VFP VME19_MODUL_ADD / DEL / ZAP, VME19_A_VYPOCTY) >>>

        /// <summary> VFP VME19_MODUL_ADD: pripravi modul a otevre dialog modulu / nakovku </summary>
        void Modul(AkceModulu akce, bool zprava = true)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            var n = v.PripravModul( akce, VybranyModul, zprava );
            if (n == null)
                return;
            bool ok;
            using (new PrepocetKurzor())
                ok = n.Modul.FNakovek ? new NakovekOkno( Okno, v, n ).Zobraz() : new ModulOkno( Okno, v, n ).Zobraz();
            v.Tmx.FModify = false;
            if (ok)
            {
                pageBase.ZvyraznenyKlic = n.Modul.FKey;
                PoZmene();
                VybratModul( n.Modul.FKey );
            }
        }

        void VybratModul(string klic)
        {
            int s = sloupceModulu.FindIndex( m => m.FKey == klic );
            if (s < 0 || pageBase.Radky == null || pageBase.Radky.Count == 0)
                return;
            MrizkaModulu.CurrentCell = new DataGridCellInfo( pageBase.Radky[ 0 ], MrizkaModulu.Columns[ s + 1 ] );
            MrizkaModulu.SelectedCells.Clear();
            MrizkaModulu.SelectedCells.Add( MrizkaModulu.CurrentCell );
        }

        private void NakovekVlevo_Click(object sender, RoutedEventArgs e) => Modul( AkceModulu.NakovekVlevo );
        private void NakovekVpravo_Click(object sender, RoutedEventArgs e) => Modul( AkceModulu.NakovekVpravo );
        private void Pridat_Click(object sender, RoutedEventArgs e) => Modul( AkceModulu.Pridat );
        private void Vlozit_Click(object sender, RoutedEventArgs e) => Modul( AkceModulu.Vlozit );
        private void Opravit_Click(object sender, RoutedEventArgs e) => Modul( AkceModulu.Opravit );

        private void Smazat_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            Modul m = VybranyModul;
            if (v == null || m == null)
                return;
            if (!Msg.YesNo( v.Moduly.Count < 2 ? "Opravdu vymazat modul ?" : "Opravdu vymazat tento modul ?", "Vymazat modul" ))
                return;
            using (new WaitCursor())
                if (!v.SmazModul( m ))
                    return;
            PoZmene();
        }

        private void SmazatVse_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null || !Msg.YesNo( "Vymazat všechny moduly výkovku ?", "Vymazat vše" ))
                return;
            v.SmazVse();
            PoZmene();
        }

        /// <summary> VFP VME19_A_VYPOCTY '1' - vypocet toleranci, kovanych rozmeru a hmotnosti </summary>
        private void Vypocet_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            using (new WaitCursor())
                v.PrepocetVykovku();
            PoZmene();
        }

        #endregion

        #region <<< Tisk, nacrt nakovku (VFP VME19_PRINT, VME19_NACRT_N1) >>>

        /// <summary> VFP VME19_CMD006 - tisk vykovku (sestava REPGN) </summary>
        private void Tisk_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            try
            {
                System.Drawing.Bitmap obraz;
                using (new WaitCursor())
                    obraz = pageBase.NacrtProTisk();
                using (obraz)
                using (new PrepocetKurzor())
                    Kresleni.VykovekTisk.Tisk( v, obraz );
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Tisk výkovku" );
            }
        }

        /// <summary>
        /// VFP VME19_CMD018 -> VME19_NACRT_N1 -> NAC01_NAKOVEK: prohlidka nacrtu nakovku (D94 druh 08 k vykresu) v JISNACRT;
        /// vice nacrtu - JISNACRT nabidne vyber, BC pro prilohu DT_OBR
        /// </summary>
        private void NacrtNakovku_Click(object sender, RoutedEventArgs e)
        {
            var h = pageBase.Data?.Hlavicka;
            if (h == null || h.F224.Length == 0)
                return;
            try
            {
                object o = SpravaDat.Scalar( "SELECT COUNT(*) FROM dbo.D94 WHERE F9402 = '08' AND F9403 = @f224", new { f224 = h.F224 } );
                if (Convert.ToInt32( o ?? 0 ) == 0)
                {
                    Msg.Ok( "Náčrt nákovků neexistuje." );
                    return;
                }
                ParamKey pk = new ParamKey( "T" );
                pk.AddT( "F9401", "" );
                pk.AddT( "F9402", "08" );
                pk.AddT( "F9403", h.F224 );
                pk.AddT( "FRW", "2" );
                pk.AddT( "F201", h.F201 );
                StartExterniProces.Call( "JISNACRT.EXE", SpravaParametru.CreateParJson( "TMQ", pk ), false );
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Náčrt nákovků - spuštění JISNACRT" );
            }
        }

        /// <summary>
        /// VFP VME19_EXPORT (menu "Pokračovat do hrubovacího náčrtu", jen hrubovna): nacrt vykovku se zvetsi, zarovna na rastr
        /// a otevre v JISNACRT jako novy hrubovaci nacrt (druh 04, objekt = vykres F224); ulozi se az v JISNACRT
        /// </summary>
        private void HrubNacrt_Click(object sender, RoutedEventArgs e)
        {
            var h = pageBase.Data?.Hlavicka;
            if (h == null || h.F224.Length == 0)
                return;
            try
            {
                if (!SmiUpravitNacrt( "04" ))
                {
                    Msg.Ok( "Hrubovací náčrt: nemáte oprávnění k úpravě." );
                    return;
                }
                double? zvetseni = ZvetseniOkno.Zadej( Okno, Kresleni.VykovekExport.ZvetseniVychozi, out bool rastr );
                if (zvetseni == null)
                    return;
                string soubor;
                using (new WaitCursor())
                {
                    var (prvky, posunX, posunY) = pageBase.NacrtProExport();
                    if (prvky == null)
                        return;
                    soubor = Kresleni.VykovekExport.UlozSoubor( Kresleni.VykovekExport.Prevod( prvky, posunX, posunY, zvetseni.Value, rastr ) );
                }
                ParamKey pk = new ParamKey( "T" );
                pk.AddT( "F9401", "NEW" );          // VFP _XGNH: vzdy novy nacrt
                pk.AddT( "F9402", "04" );
                pk.AddT( "F9403", h.F224 );
                pk.AddT( "FRW", "1" );
                pk.AddT( "F201", h.F201 );
                pk.AddT( "IMPORT", soubor );
                StartExterniProces.Call( "JISNACRT.EXE", SpravaParametru.CreateParJson( "TMQ", pk ), false );
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Hrubovací náčrt - spuštění JISNACRT" );
            }
        }

        /// <summary> opravneni k uprave druhu nacrtu - stejne pravidlo jako JISNACRT (T2 F9402H: role + druh, spravce 001 vse) </summary>
        static bool SmiUpravitNacrt(string druh)
        {
            var role = LibCast.SetParamList( Goa.Roles ?? "" ).Select( r => (r ?? "").Trim() ).Where( r => r.Length > 0 ).ToList();
            if (role.Contains( "001" ))
                return true;
            if (!SpravaDat.DataFromSelectHide( "_vyk_nacrt_prava", "SELECT RTRIM(klic) AS klic FROM dbo.t2 WHERE hodnota = 'F9402H' AND f0 = ' '" ))
                return false;
            var prava = new HashSet<string>( Goa.TableEnum( "_vyk_nacrt_prava" ).Select( r => $"{r[ "klic" ]}".Trim() ), StringComparer.OrdinalIgnoreCase );
            return role.Any( r => prava.Contains( r + druh ) );
        }

        #endregion

        #region <<< Ulozeni (VFP menu VME19_02) >>>

        /// <summary> tlacitko Ulozit - nabidka podle VFP VME19_02 (skip = dostupnost, cond / role = viditelnost) </summary>
        private void Ulozit_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            MiUlozitOpravu.IsEnabled = v.LzeUlozitOpravu;
            bool spravce = Goa.JeRole( "001" );
            SepZasobnik.Visibility = MiDoZasobniku.Visibility = MiPriraditBc.Visibility = spravce ? Visibility.Visible : Visibility.Collapsed;
            MiDoZasobniku.IsEnabled = v.LzeDoZasobniku;
            MiPriraditBc.IsEnabled = v.LzePriraditKBc;
            MenuUlozit.PlacementTarget = BtnUlozit;
            MenuUlozit.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            MenuUlozit.IsOpen = true;
        }

        private void UlozitOpravu_Click(object sender, RoutedEventArgs e) => Ulozit( false );

        private void UlozitNove_Click(object sender, RoutedEventArgs e) => Ulozit( true );

        /// <summary> VFP VME19_02 #010 / #020 - po ulozeni VFP zavrel formular, zde se nacte ulozene provedeni </summary>
        void Ulozit(bool noveProvedeni)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            bool ok;
            using (new WaitCursor())
            using (new PrepocetKurzor())
                ok = v.Uloz( noveProvedeni );
            if (!ok)
            {
                Zobrazit();
                return;
            }
            string f213 = v.Hlavicka.F213;
            pageBase.FDA01 = v.Hlavicka.FDA01;
            pageBase.FDA01Z = "";
            using (new WaitCursor())
                pageBase.Nacist();
            pageBase.Stav = $"Výkovek uložen jako provedení: {f213}";
        }

        /// <summary> VFP VME19_02 #040 - toto provedeni do zasobniku (xSetLastKey FDA01ZAS) </summary>
        private void DoZasobniku_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v != null && v.DoZasobniku())
                pageBase.Stav = $"Provedení {v.Hlavicka.F213} ({v.Hlavicka.FDA01}) vloženo do zásobníku.";
        }

        /// <summary> VFP VME19_02 #050 - priradit toto provedeni k b.c. (VME19_A_PROV_BC) </summary>
        private void PriraditBc_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            bool ok;
            using (new PrepocetKurzor())
                ok = v.PriraditKBc();
            if (ok)
            {
                pageBase.ObnovitZahlavi();
                pageBase.Stav = $"Provedení {v.Hlavicka.F213} přiřazeno k b.č. {v.Hlavicka.F202}.";
            }
            Zobrazit();
        }

        #endregion

        #region <<< Zabiracky (VFP VME19_ZAB_00 .. ZAB_14, menu VME19_03) >>>

        /// <summary> polozka comba cislo zabiracky (VFP VME19_CBO011) </summary>
        sealed class ZabPolozka
        {
            public Zabiracka Zab { get; set; }
            public string Text { get; set; }
            public override string ToString() => Text;
        }

        // rozmery pasu zabiracky v souradnicich nacrtu (VFP CNT009: delky modulu top 65, useky top 90; CNT010 radek 60)
        const double PasModulyY = 4, PasModulyV = 22, PasUsekY = 30, PasZadaniV = 62, PasRadekV = 44;

        static readonly Brush ZabBarvaSpojit = new SolidColorBrush( Color.FromRgb( 255, 224, 224 ) );
        static readonly Brush ZabBarvaVyrazen = new SolidColorBrush( Color.FromRgb( 232, 232, 232 ) );
        static readonly Brush ZabBarvaAktualni = new SolidColorBrush( Color.FromRgb( 255, 248, 214 ) );

        /// <summary> VFP VME19_ZAB_00 - prepinani vykovek / zabiracky </summary>
        private void Zabiracky_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            bool rezim = v != null && BtnZabiracky.IsChecked == true;
            if (rezim == pageBase.RezimZabiracek)
                return;         // nastaveni z Tlacitka()
            pageBase.RezimZabiracek = rezim;
            if (pageBase.RezimZabiracek && v.AktualniZabiracka == null)
                v.NovaZabiracka();
            ObnovitZabiracky();
        }

        /// <summary> po zmene zabiracky: barvy modulu v nacrtu (VFP ZAB_14), panel, pas </summary>
        void ObnovitZabiracky()
        {
            pageBase.PripravNacrt();
            Zobrazit();
        }

        /// <summary> panel zabiracky (VFP VME19_CNT009) a pas pod nacrtem </summary>
        void NaplnZabiracky()
        {
            var v = pageBase.Data;
            if (!pageBase.RezimZabiracek || v == null)
            {
                PasZabiracek.Children.Clear();
                PasZabiracek.Height = 0;
                return;
            }
            Zabiracka akt = v.AktualniZabiracka;
            plnim = true;
            try
            {
                var polozky = v.Zabiracky.OrderBy( z => z.Fz1, StringComparer.Ordinal )
                                .Select( z => new ZabPolozka { Zab = z, Text = z.Uzavrena ? z.Popis : $"{z.Fz1}  (nová)" } ).ToList();
                CboZabiracka.ItemsSource = polozky;
                CboZabiracka.SelectedItem = polozky.FirstOrDefault( p => p.Zab == akt );
                CboPrurez.ItemsSource = VykovekUtility.Vykovek.ZabirackyPrurezy();
                CboPrurez.SelectedValue = akt?.FTyp ?? "";
                bool q = akt?.FTyp == "Q";
                LblZabA.Text = q ? "A:" : "D:";
                LblZabA.Visibility = TxtZabA.Visibility = akt != null && "DQH".Contains( akt.FTyp ) && akt.FTyp.Length == 1 ? Visibility.Visible : Visibility.Collapsed;
                LblZabB.Visibility = TxtZabB.Visibility = q ? Visibility.Visible : Visibility.Collapsed;
                TxtZabA.Text = akt == null || akt.FA == 0 ? "" : akt.FA.ToString();
                TxtZabB.Text = akt == null || akt.FB == 0 ? "" : akt.FB.ToString();
                int useku = akt == null ? 0 : v.UsekyZabiracky( akt ).Count;
                BtnZabVypocet.IsEnabled = akt != null && akt.FA > 0;
                BtnZabUzavrit.IsEnabled = useku > 0;
                BtnZabUzavrit.Content = akt != null && akt.Uzavrena ? "uložit změny zabíračky" : "uložit tuto zabíračku";
                BtnZabSmazat.IsEnabled = akt != null && (akt.Uzavrena || useku > 0);
                BtnZabNova.IsEnabled = akt != null && akt.Uzavrena;
                BtnZabUlozitDb.IsEnabled = v.LzeUlozitZabiracky;
                BtnZabSmazatVse.IsEnabled = v.Zabiracky.Any( z => z.Uzavrena ) || useku > 0;
            }
            finally
            {
                plnim = false;
            }
            KresliPas();
        }

        /// <summary>
        /// pas pod nacrtem: delky modulu aktualni zabiracky (klikaci, VFP T2_), useky (VFP T3_ - kota s delkou)
        /// a seznam uzavrenych zabiracek (VFP ZAB_07, CNT010)
        /// </summary>
        void KresliPas()
        {
            var v = pageBase.Data;
            PasZabiracek.Children.Clear();
            Zabiracka akt = v.AktualniZabiracka;
            var uzavrene = v.UzavreneZabiracky;
            PasZabiracek.Height = PasZadaniV + (uzavrene.Count > 0 ? 6 + uzavrene.Count * PasRadekV : 0);

            // --- zadavana / zobrazena zabiracka ---
            var polohy = v.PolohyModulu( akt );
            if (polohy.Count == 0)
            {
                PasText( akt == null ? "" : "Zvolte průřez a rozměr zabíračky, pak „výpočet délek“.", 10, PasModulyY + 2, Brushes.DimGray, false );
            }
            else
            {
                var ozn = v.Moduly.GroupBy( m => m.FKey ).ToDictionary( g => g.Key, g => (g.First().FOzn ?? "").Trim() );
                foreach (var p in polohy)
                {
                    var zm = p.Modul;
                    string fvyb = zm.FVyb;
                    var box = new Border
                    {
                        Width = Math.Max( 4, p.FWidth - 2 ),
                        Height = PasModulyV,
                        BorderBrush = fvyb == "2" ? Brushes.Gray : Brushes.Firebrick,
                        BorderThickness = new Thickness( fvyb == "3" ? 4 : 1, 1, 1, 1 ),
                        Background = fvyb == "1" || fvyb == "3" ? ZabBarvaSpojit : fvyb == "2" ? ZabBarvaVyrazen : Brushes.White,
                        Cursor = Cursors.Hand,
                        Tag = zm.FKey,
                        ToolTip = $"{(ozn.TryGetValue( zm.FKey, out string o ) ? o : "")}  zabírací délka {zm.FDelka} mm, hmotnost {zm.FHmot} kg\n"
                                + (fvyb == "1" ? "spojen se sousedním" : fvyb == "3" ? "začátek nové spojené skupiny" : fvyb == "2" ? "vyřazen" : "samostatný")
                                + "\nklik = spojit, Shift+klik = nová skupina, pravé tlačítko = vyřadit, dvojklik = upravit délku",
                        Child = new TextBlock
                        {
                            Text = zm.FDelka.ToString(),
                            FontWeight = FontWeights.Bold,
                            FontFamily = new FontFamily( "Courier New" ),
                            Foreground = fvyb == "2" ? Brushes.Gray : Brushes.Blue,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            TextDecorations = fvyb == "2" ? TextDecorations.Strikethrough : null
                        }
                    };
                    box.MouseLeftButtonDown += ModulZabiracky_Click;
                    box.MouseRightButtonUp += ModulZabiracky_Click;
                    Canvas.SetLeft( box, p.FLeft + 1 );
                    Canvas.SetTop( box, PasModulyY );
                    PasZabiracek.Children.Add( box );
                }
                foreach (ZabirackaUsek u in v.UsekyZabiracky( akt ))
                    PasKota( u, PasUsekY, Brushes.Firebrick );
            }

            // --- uzavrene zabiracky (VFP ZAB_07) ---
            if (uzavrene.Count == 0)
                return;
            double y = PasZadaniV;
            PasZabiracek.Children.Add( new Rectangle { Width = 800, Height = 1, Fill = Brushes.Silver } );
            Canvas.SetTop( PasZabiracek.Children[ PasZabiracek.Children.Count - 1 ], y + 2 );
            y += 6;
            foreach (Zabiracka z in uzavrene)
            {
                var radek = new Border
                {
                    Width = 800,
                    Height = PasRadekV - 2,
                    Background = z == akt ? ZabBarvaAktualni : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Tag = z,
                    ToolTip = "Zobrazit zabíračku"
                };
                radek.MouseLeftButtonUp += ZabirackaSeznam_Click;
                Canvas.SetTop( radek, y );
                PasZabiracek.Children.Add( radek );
                PasText( z.Popis, 5, y + 1, Brushes.DarkSlateBlue, true, false );
                foreach (ZabirackaUsek u in v.UsekyZabiracky( z ))
                    PasKota( u, y + 16, Brushes.Black );
                y += PasRadekV;
            }
        }

        TextBlock PasText(string text, double x, double y, Brush barva, bool tucne, bool hitTest = true)
        {
            var t = new TextBlock { Text = text, Foreground = barva, FontWeight = tucne ? FontWeights.Bold : FontWeights.Normal, IsHitTestVisible = hitTest };
            Canvas.SetLeft( t, x );
            Canvas.SetTop( t, y );
            PasZabiracek.Children.Add( t );
            return t;
        }

        /// <summary> kota useku: svisle cary na krajich, vodorovna cara se sipkami, delka nad carou (VFP txtVkota1, linVKota1/2, imgVsipka) </summary>
        void PasKota(ZabirackaUsek u, double y, Brush barva)
        {
            double x1 = u.FLeft, x2 = u.FLeft + u.FWidth, yc = y + 16;
            void Cara(double ax, double ay, double bx, double by)
                => PasZabiracek.Children.Add( new Line { X1 = ax, Y1 = ay, X2 = bx, Y2 = by, Stroke = barva, StrokeThickness = 1, IsHitTestVisible = false } );
            Cara( x1, y + 4, x1, y + 22 );
            Cara( x2, y + 4, x2, y + 22 );
            Cara( x1, yc, x2, yc );
            if (u.FWidth >= 14)
            {
                PasZabiracek.Children.Add( new Polygon { Points = new PointCollection { new Point( x1, yc ), new Point( x1 + 7, yc - 3 ), new Point( x1 + 7, yc + 3 ) }, Fill = barva, IsHitTestVisible = false } );
                PasZabiracek.Children.Add( new Polygon { Points = new PointCollection { new Point( x2, yc ), new Point( x2 - 7, yc - 3 ), new Point( x2 - 7, yc + 3 ) }, Fill = barva, IsHitTestVisible = false } );
            }
            var t = new TextBlock { Text = u.FDelka.ToString(), Foreground = barva, FontWeight = FontWeights.Bold, IsHitTestVisible = false };
            t.Measure( new Size( double.PositiveInfinity, double.PositiveInfinity ) );
            Canvas.SetLeft( t, x1 + (u.FWidth - t.DesiredSize.Width) / 2 );
            Canvas.SetTop( t, yc - t.DesiredSize.Height );
            var pozadi = new Rectangle { Width = t.DesiredSize.Width + 4, Height = t.DesiredSize.Height - 2, Fill = PasZabiracek.Background, IsHitTestVisible = false };
            Canvas.SetLeft( pozadi, x1 + (u.FWidth - t.DesiredSize.Width) / 2 - 2 );
            Canvas.SetTop( pozadi, yc - t.DesiredSize.Height + 1 );
            PasZabiracek.Children.Add( pozadi );
            PasZabiracek.Children.Add( t );
        }

        /// <summary> stav modulu pred poslednim klikem (dvojklik prvni klik vrati) </summary>
        string vybPredKlikem;

        /// <summary>
        /// VFP txtVkota -> VME19_ZAB_04 + ZAB_14: klik na delku modulu; dvojklik = rucni uprava delky (VFP editovatelne pole)
        /// <br>ClickCount pocita WPF podle casu a polohy, ne podle prvku - plati i po prekresleni pasu prvnim klikem</br>
        /// </summary>
        private void ModulZabiracky_Click(object sender, MouseButtonEventArgs e)
        {
            var v = pageBase.Data;
            if (!(sender is FrameworkElement f) || !(f.Tag is string fkey) || v == null)
                return;
            e.Handled = true;
            if (e.ChangedButton == MouseButton.Left && e.ClickCount >= 2)
            {
                v.NastavVybModuluZabiracky( fkey, vybPredKlikem );
                ObnovitZabiracky();
                UpravitDelkuModulu( fkey );
                return;
            }
            vybPredKlikem = v.VybModuluZabiracky( fkey );
            v.KlikNaModulZabiracky( fkey, e.ChangedButton == MouseButton.Right, (Keyboard.Modifiers & ModifierKeys.Shift) != 0 );
            ObnovitZabiracky();
        }

        /// <summary> editacni pole pres delku modulu v pasu: Enter / opusteni = potvrdit, Esc = zrusit </summary>
        void UpravitDelkuModulu(string fkey)
        {
            var box = PasZabiracek.Children.OfType<Border>().FirstOrDefault( b => b.Tag as string == fkey );
            var v = pageBase.Data;
            if (box == null || v == null)
                return;
            var tb = new TextBox
            {
                Text = (box.Child as TextBlock)?.Text ?? "",
                Width = Math.Max( 40, box.Width ),
                Height = PasModulyV,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily( "Courier New" ),
                Foreground = Brushes.Blue,
                BorderBrush = Brushes.Blue,
                BorderThickness = new Thickness( 2 )
            };
            Canvas.SetLeft( tb, Canvas.GetLeft( box ) + (box.Width - tb.Width) / 2 );
            Canvas.SetTop( tb, PasModulyY );
            bool hotovo = false;
            void Konec(bool potvrdit)
            {
                if (hotovo)
                    return;
                hotovo = true;
                if (potvrdit && int.TryParse( tb.Text.Trim(), out int n ))
                    v.ZmenDelkuModuluZabiracky( fkey, n );
                Dispatcher.BeginInvoke( new Action( ObnovitZabiracky ) );
            }
            tb.KeyDown += (s, a) =>
            {
                if (a.Key == Key.Enter || a.Key == Key.Escape)
                {
                    a.Handled = true;
                    Konec( a.Key == Key.Enter );
                }
            };
            tb.LostKeyboardFocus += (s, a) => Konec( true );
            PasZabiracek.Children.Add( tb );
            tb.Focus();
            tb.SelectAll();
        }

        /// <summary> klik na zabiracku v seznamu = VFP combo cislo (ZAB_09) </summary>
        private void ZabirackaSeznam_Click(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement f) || !(f.Tag is Zabiracka z) || pageBase.Data == null)
                return;
            e.Handled = true;
            PrevzitRozmery();
            pageBase.Data.VyberZabiracku( z );
            ObnovitZabiracky();
        }

        private void Zabiracka_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            pageBase.Data.VyberZabiracku( (CboZabiracka.SelectedItem as ZabPolozka)?.Zab );
            ObnovitZabiracky();
        }

        /// <summary> VFP VME19_CBO001 fvalid = ZAB_06 '0' </summary>
        private void Prurez_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (plnim || pageBase.Data == null)
                return;
            pageBase.Data.ZmenPrurez( CboPrurez.SelectedValue as string ?? "" );
            ObnovitZabiracky();
            TxtZabA.Focus();
        }

        /// <summary> rozmery z poli do aktualni zabiracky; vraci true = zmena </summary>
        bool PrevzitRozmery()
        {
            var z = pageBase.Data?.AktualniZabiracka;
            if (z == null)
                return false;
            int fa = Vfp.N( DialogPrvky.Hodnota( TxtZabA ) ), fb = z.FTyp == "Q" ? Vfp.N( DialogPrvky.Hodnota( TxtZabB ) ) : 0;
            if (fa == z.FA && fb == z.FB)
                return false;
            pageBase.Data.ZmenRozmer( Math.Max( 0, fa ), Math.Max( 0, fb ) );
            return true;
        }

        private void ZabRozmer_LostFocus(object sender, RoutedEventArgs e)
        {
            if (plnim || !PrevzitRozmery())
                return;
            NaplnZabiracky();
            Tlacitka();
        }

        /// <summary> Enter v rozmeru: u A pri prurezu Q prejde na B, jinak vypocet delek </summary>
        private void ZabRozmer_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            PrevzitRozmery();
            if (sender == TxtZabA && TxtZabB.Visibility == Visibility.Visible && pageBase.Data?.AktualniZabiracka?.FB == 0)
            {
                NaplnZabiracky();
                TxtZabB.Focus();
                return;
            }
            ZabVypocet_Click( sender, e );
        }

        /// <summary> VFP VME19_ZAB_02 </summary>
        private void ZabVypocet_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            PrevzitRozmery();
            if (!v.VypocetZabiracky())
                pageBase.Stav = "Není zadán průřez zabíračky (typ a rozměr, u kvadrátu i B).";
            else
                pageBase.Stav = "";
            ObnovitZabiracky();
        }

        /// <summary> VFP VME19_ZAB_10 </summary>
        private void ZabUzavrit_Click(object sender, RoutedEventArgs e)
        {
            PrevzitRozmery();
            if (pageBase.Data?.UzavritZabiracku() == true)
                ObnovitZabiracky();
        }

        /// <summary> VFP VME19_ZAB_08 tmq.fz0 </summary>
        private void ZabSmazat_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            var z = v?.AktualniZabiracka;
            if (z == null)
                return;
            if (z.Uzavrena && !Msg.YesNo( $"Vymazat zabíračku {z.Popis} ?", "Zabíračky" ))
                return;
            v.SmazZabiracku( z );
            ObnovitZabiracky();
        }

        private void ZabNova_Click(object sender, RoutedEventArgs e)
        {
            pageBase.Data?.VyberZabiracku( null );
            ObnovitZabiracky();
        }

        /// <summary> VFP VME19_03 #010 - vymazat vsechny zabiracky </summary>
        private void ZabSmazatVse_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null || !Msg.YesNo( "Vymazat všechny zabíračky výkovku ?", "Zabíračky" ))
                return;
            v.SmazZabiracku( null );
            ObnovitZabiracky();
        }

        /// <summary> VFP VME19_ZAB_13 - znovunacteni zabiracek </summary>
        private void ZabZnovu_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            using (new WaitCursor())
                v.ZnovuNactiZabiracky();
            ObnovitZabiracky();
        }

        /// <summary> VFP VME19_03 #020 - ulozit zabiracky (ZAB_11) </summary>
        private void ZabUlozitDb_Click(object sender, RoutedEventArgs e)
        {
            var v = pageBase.Data;
            if (v == null)
                return;
            PrevzitRozmery();
            bool ok;
            using (new WaitCursor())
            using (new PrepocetKurzor())
                ok = v.UlozJenZabiracky();
            if (ok)
                pageBase.Stav = $"Zabíračky uloženy k provedení {v.Hlavicka.F213} ({v.UzavreneZabiracky.Count}).";
            ObnovitZabiracky();
        }

        #endregion

        #region <<< Editace bunky mrizky (VFP VME19_X_GET_WHEN / POST) >>>

        private void MrizkaModulu_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && (e.OriginalSource as DependencyObject)?.FindParent<DataGridCell>() != null)
            {
                e.Handled = true;
                UpravitBunku();
            }
        }

        private void MrizkaModulu_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F2 || e.Key == Key.Enter)
            {
                e.Handled = true;
                UpravitBunku();
            }
            else if (e.Key == Key.Delete && VybranyModul != null)
            {
                e.Handled = true;
                Smazat_Click( sender, e );
            }
        }

        /// <summary> editace hodnoty bunky - podle radku (VFP tmw.ffld) a druhu sloupce (modul / nakovek) </summary>
        void UpravitBunku()
        {
            var v = pageBase.Data;
            Modul m = VybranyModul;
            var radek = MrizkaModulu.CurrentCell.Item as RadekMrizky;
            if (v == null || m == null || radek == null)
                return;
            string pole = radek.Pole;
            if (pole == "00")
            {
                Modul( AkceModulu.Opravit, false );      // VFP: radek modul = oprava modulu v dialogu
                return;
            }
            Point kde = PoziceBunky();
            string titulek = $"  {(m.FOzn ?? "").Trim()}  {radek.Popis}";
            bool nak = m.FNakovek;
            var n = v.PripravModul( AkceModulu.Opravit, m, false );
            v.Tmx.FModify = false;
            if (n == null)
                return;
            Modul k = n.Modul;
            double[] r;
            string s;
            bool zmena = false, delkPridavek = false;
            switch (pole)
            {
                case "01" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FAc } )) != null) { k.FAc = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "02" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FBc } )) != null) { k.FBc = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "05" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FDc } )) != null) { k.FDc = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "06" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FLc } )) != null) { k.FLc = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "09" when !nak:
                    if ((s = EditorBunky.Volba( Okno, kde, titulek, VykovekUtility.Vykovek.Pridavky(), k.FTollX )) != null) { k.FTollX = s; zmena = delkPridavek = true; }
                    break;
                case "09":
                    if ((s = EditorBunky.Volba( Okno, kde, titulek, VykovekUtility.Vykovek.NakovkyVypocet(), k.FNRucne )) != null) { k.FNRucne = s; zmena = true; }
                    break;
                case "10" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FAk, k.FAtp, k.FAtm } )) != null)
                    { k.FAk = Vfp.N( r[ 0 ] ); k.FAtp = Vfp.N( r[ 1 ] ); k.FAtm = Vfp.N( r[ 2 ] ); zmena = true; }
                    break;
                case "10" when k.FNRucne == "R":
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.F2706 } )) != null) { k.F2706 = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "13" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FBk, k.FBtp, k.FBtm } )) != null)
                    { k.FBk = Vfp.N( r[ 0 ] ); k.FBtp = Vfp.N( r[ 1 ] ); k.FBtm = Vfp.N( r[ 2 ] ); zmena = true; }
                    break;
                case "13":
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.F2707 } )) != null) { k.F2707 = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "22" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FDk, k.FDtp, k.FDtm } )) != null)
                    { k.FDk = Vfp.N( r[ 0 ] ); k.FDtp = Vfp.N( r[ 1 ] ); k.FDtm = Vfp.N( r[ 2 ] ); zmena = true; }
                    break;
                case "25" when !nak:
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.FLk } )) != null) { k.FLk = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "25":
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { k.F2705 } )) != null) { k.F2705 = Vfp.N( r[ 0 ] ); zmena = true; }
                    break;
                case "26":
                    // % hmotnosti - jen zapis (VFP: jen naplni sloupce)
                    if ((r = EditorBunky.Cisla( Okno, kde, titulek, new double[] { m.FDgPz }, desetinne: true )) != null)
                    {
                        m.FDgPz = Vfp.Round( r[ 0 ], 2 );
                        v.Zmeneno = true;
                        PoZmene();
                    }
                    return;
                default:
                    return;     // bunka se needituje
            }
            if (!zmena)
                return;
            bool ok;
            using (new WaitCursor())
                ok = nak ? v.PotvrdNakovek( n ) : v.PotvrdModul( n, delkPridavek, zMrizky: true );
            if (ok)
                PoZmene();
        }

        /// <summary> poloha editoru bunky na obrazovce (pod vybranou bunkou) </summary>
        Point PoziceBunky()
        {
            try
            {
                var cell = MrizkaModulu.CurrentCell;
                var bunka = cell.Column?.GetCellContent( cell.Item )?.FindParent<DataGridCell>();
                if (bunka != null)
                {
                    Point p = bunka.PointToScreen( new Point( 0, bunka.ActualHeight ) );
                    var src = PresentationSource.FromVisual( this );
                    if (src?.CompositionTarget != null)
                        p = src.CompositionTarget.TransformFromDevice.Transform( p );
                    return p;
                }
            }
            catch { }
            return new Point( double.NaN, double.NaN );
        }

        #endregion

        private void Obnovit_Click(object sender, RoutedEventArgs e) => JisRefresh_Data();

        private void TestNacist_Click(object sender, RoutedEventArgs e)
        {
            if (MaNeulozeneZmeny && !Msg.YesNo( "Výkovek má neuložené změny.\nZahodit změny a načíst jiný výkovek ?", "Načíst" ))
                return;
            pageBase.FDA01 = pageBase.TestFDA01.Trim();
            pageBase.F201 = pageBase.TestF201.Trim();
            pageBase.F224 = pageBase.TestF224.Trim();
            pageBase.FDA01Z = pageBase.TestFDA01Z.Trim();
            pageBase.FHRUB = pageBase.TestHrub ? "1" : "";
            using (new WaitCursor())
                pageBase.Nacist();
        }

        /// <summary> behem modalniho dialogu bez cekaciho kurzoru </summary>
        sealed class PrepocetKurzor : IDisposable
        {
            readonly Cursor puvodni = Mouse.OverrideCursor;
            public PrepocetKurzor() => Mouse.OverrideCursor = null;
            public void Dispose() => Mouse.OverrideCursor = puvodni;
        }
    }


    static class VizualniStrom
    {
        public static T FindParent<T>(this DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T))
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent( d ) : LogicalTreeHelper.GetParent( d );
            return d as T;
        }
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
        /// <summary> parametr FHRUB = "1": hrubovna (VFP VME19_CALL_HR / VME19_CALL_HRV - tmq.fhrub) </summary>
        public string FHRUB { get; set; } = "";
        /// <summary> hrubovna (VFP tmq.fhrub): normy skupiny HRUB1, vypocty hrubovny, pokracovani do hrubovaciho nacrtu </summary>
        public bool Hrubovaci => (FHRUB ?? "").Trim() == "1";

        /// <summary> nacteny vykovek </summary>
        public VykovekUtility.Vykovek Data { get; private set; }
        /// <summary> radky mrizky modulu </summary>
        public List<RadekMrizky> Radky { get; private set; }
        /// <summary> klic modulu zvyrazneneho v nacrtu (VFP VME19_MODUL_HIGLIGHT, tmq.fclrhigh) </summary>
        public string ZvyraznenyKlic { get; set; } = "";
        /// <summary> rezim zabiracky (VFP tmq.frezzab) </summary>
        public bool RezimZabiracek { get; set; }

        // --- zahlavi ---
        string _Nadpis = "VÝKOVEK", _Provedeni = "", _Zakazka = "", _Bc = "", _Vykres = "", _Zakaznik = "", _Stav = "", _NeulozenoText = "";
        public string Nadpis { get => _Nadpis; set => SetField( ref _Nadpis, value ); }
        public string Provedeni { get => _Provedeni; set => SetField( ref _Provedeni, value ); }
        public string Zakazka { get => _Zakazka; set => SetField( ref _Zakazka, value ); }
        public string Bc { get => _Bc; set => SetField( ref _Bc, value ); }
        public string Vykres { get => _Vykres; set => SetField( ref _Vykres, value ); }
        public string Zakaznik { get => _Zakaznik; set => SetField( ref _Zakaznik, value ); }
        public string Stav { get => _Stav; set => SetField( ref _Stav, value ); }
        public string NeulozenoText { get => _NeulozenoText; set => SetField( ref _NeulozenoText, value ); }

        // --- test panel (samostatne spusteni nebo ladeni) ---
        public Visibility TestVisibility => Goa.Externi == 0 || Debugger.IsAttached ? Visibility.Visible : Visibility.Collapsed;
        public string TestFDA01 { get; set; } = "";
        public string TestF201 { get; set; } = "";
        public string TestF224 { get; set; } = "";
        public string TestFDA01Z { get; set; } = "";
        public bool TestHrub { get; set; }

        public void CreateDataBind()
        {
            ParamClear();
            ParamAdd( () => F201, "" );
            ParamAdd( () => F224, "" );
            ParamAdd( () => FDA01, "" );
            ParamAdd( () => FDA01Z, "" );
            ParamAdd( () => FHRUB, "" );
            ReadParameters();    // parametry volani (TMQ) nebo ulozene z posledniho spusteni

            TestFDA01 = FDA01;
            TestF201 = F201;
            TestF224 = F224;
            TestFDA01Z = FDA01Z;
            TestHrub = Hrubovaci;
            MultiPropertyChanged( nameof( TestFDA01 ), nameof( TestF201 ), nameof( TestF224 ), nameof( TestFDA01Z ), nameof( TestHrub ) );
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
                ZvyraznenyKlic = "";
                Data = VykovekUtility.Vykovek.Nacti( F201, F224, FDA01, FDA01Z );
                if (Data != null)
                {
                    Data.Hrubovna = Hrubovaci;
                    Data.Otazka = s => Msg.YesNo( s, "Výkovek" );
                    Data.Zprava = s => Msg.Ok( s );
                    Data.Zmeneno = false;
                    PripravNacrt();
                }
                Radky = Data?.RadkyMrizky();
                Zahlavi();
                if (Data != null && Data.Hlavicka.F224.Length == 0)
                    Stav = F201.Length + F224.Length + FDA01.Length + FDA01Z.Length == 0
                        ? "Informativní výpočet bez výkresu (VFP VME19_CALL) - výkovek nelze uložit."
                        : "Výkovek nenalezen (zadejte provedení FDA01, BČ F201 nebo výkres F224).";
                Stranka?.Zobrazit();
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Vykovek - Nacist" );
            }
        }

        /// <summary> po zmene dat: nacrt (dopocte oznaceni modulu) a radky mrizky </summary>
        public void PoZmeneDat()
        {
            if (Data == null)
                return;
            PripravNacrt();
            Radky = Data.RadkyMrizky();
        }

        /// <summary> priznak neulozenych zmen v zahlavi </summary>
        public void ObnovitStav() => NeulozenoText = Data?.Zmeneno == true ? "* neuloženo" : "";

        /// <summary> zahlavi po zmene provedeni / prirazeni k BC </summary>
        public void ObnovitZahlavi() => Zahlavi();

        void Zahlavi()
        {
            var h = Data?.Hlavicka ?? new HlavickaVykovku();
            // VFP VME19 Init: caption 'VÝKOVEK' pri oprave, jinak 'VYTVÁŘENÍ VÝKOVKU'
            bool oprava = h.FDA01.Length > 0 || FDA01Z.Length > 0;
            Nadpis = (oprava ? "VÝKOVEK" : "VYTVÁŘENÍ VÝKOVKU") + (Hrubovaci ? " - HRUBOVNA" : "");
            Provedeni = h.FDA01.Length == 0 ? (FDA01Z.Length > 0 ? $"nové provedení podle {FDA01Z}" : "nové provedení")
                : $"provedení {h.F213}   ({h.FDA01})" + (h.FD2 == "P" ? "   - přiřazeno k BČ" : "");
            Zakazka = h.F102.Length == 0 ? "" : $"{h.F102}   {h.F105}";
            Bc = h.F201.Length == 0 ? "" : $"{h.F202}   ({h.F201})" + (h.F204 != 0 ? $"   {h.F204} ks" : "");
            Vykres = h.F802.Length == 0 ? "" : $"{h.F802}   {h.F803}   {h.F804}".TrimEnd();
            Zakaznik = h.FNazev.Length == 0 ? "" : $"{h.FNazev}   {h.FMisto}".TrimEnd();
            ObnovitStav();
        }

        #region <<< Nacrt >>>

        /// <summary> generator nacrtu - jedna instance na formular, drzi stav mezi volanimi jako VFP objekt NCanvas </summary>
        readonly Kresleni.VykovekNacrt generator = new Kresleni.VykovekNacrt();
        readonly Kresleni.VykovekKresleni kresleni = new Kresleni.VykovekKresleni();
        /// <summary> prvky nacrtu (VFP Tmg) </summary>
        List<Kresleni.Prvek> prvky;

        /// <summary> barva zvyrazneni vybraneho modulu (VFP tmq.fclrhigh = 2 modra) </summary>
        const int BarvaZvyrazneni = 2;

        /// <summary>
        /// generator nacrtu (VFP NCanvas.DataPrepV) - pracuje nad kopiemi modulu (VFP Moduly z tmv),
        /// oznaceni modulu FOzn se prenese zpet (VFP tmv.fozn); vybrany modul se kresli modre (VFP VME19_A_MODULY fclron)
        /// <br>tvar bez modulu: nazev zatrideni doprostred plochy (VFP VME19_FRM_REFRESH TmgText(200,390,fdf05,"4"))</br>
        /// </summary>
        public void PripravNacrt()
        {
            prvky = null;
            Data.ModulyNacrtu = new List<Modul>();
            if (Data.Moduly.Count == 0)
            {
                if ((Data.Tmx.FModuly ?? "").Length == 0 && Data.Tmx.FDF05.Length > 0)
                {
                    prvky = new List<Kresleni.Prvek>();
                    Kresleni.VykovekNacrt.PridejText( prvky, 200, 390, Data.Tmx.FDF05, "4" );
                }
                return;
            }
            List<Modul> kopie = Data.Moduly.Select( m => m.Kopie() ).ToList();
            // rezim zabiracky: barvy modulu podle zabiracky (VFP VME19_ZAB_14), jinak zvyrazneni vybraneho modulu
            Dictionary<string, int> barvy = RezimZabiracek ? Data.BarvyModuluZabiracky() : null;
            foreach (Modul m in kopie)
                m.FColor = barvy != null ? (barvy.TryGetValue( m.FKey, out int b ) ? b : 0)
                         : ZvyraznenyKlic.Length > 0 && m.FKey == ZvyraznenyKlic ? BarvaZvyrazneni : 0;
            prvky = generator.Vytvor( kopie, Data.CelkR );
            for (int i = 0; i < kopie.Count; i++)
                Data.Moduly[ i ].FOzn = kopie[ i ].FOzn;
            Data.ModulyNacrtu = kopie;      // VFP cursor moduly - poloha a kreslena delka modulu pro zabiracky
        }

        /// <summary> obrazek nacrtu 800 x 500 v zadanem zvetseni (VFP NCanvas.BeforeDraw) </summary>
        public System.Windows.Media.Imaging.BitmapSource VykresliNacrt(double zvetseni)
        {
            if (prvky == null || prvky.Count == 0)
                return null;
            using (System.Drawing.Bitmap bmp = kresleni.Vykresli( generator, prvky, zvetseni ))
                return NaBitmapSource( bmp );
        }

        /// <summary> nacrt pro tisk (VFP VME19_PRINT ukladal obrazek platna) - bez zvyrazneni vybraneho modulu a barev zabiracky </summary>
        public System.Drawing.Bitmap NacrtProTisk()
        {
            if (Data == null)
                return null;
            string klic = ZvyraznenyKlic;
            bool zab = RezimZabiracek;
            ZvyraznenyKlic = "";
            RezimZabiracek = false;
            try
            {
                PripravNacrt();
                return prvky == null || prvky.Count == 0 ? null : kresleni.Vykresli( generator, prvky, Kresleni.VykovekTisk.ZvetseniTisku );
            }
            finally
            {
                ZvyraznenyKlic = klic;
                RezimZabiracek = zab;
                PripravNacrt();
            }
        }

        /// <summary>
        /// prvky nacrtu pro hrubovaci nacrt (VFP VME19_EXPORT bere Tmg) - bez zvyrazneni vybraneho modulu a barev zabiracky,
        /// posun jako na obrazovce
        /// </summary>
        public (List<Kresleni.Prvek> prvky, double posunX, double posunY) NacrtProExport()
        {
            if (Data == null)
                return (null, 0, 0);
            string klic = ZvyraznenyKlic;
            bool zab = RezimZabiracek;
            ZvyraznenyKlic = "";
            RezimZabiracek = false;
            try
            {
                PripravNacrt();
                if (prvky == null || prvky.Count == 0)
                    return (null, 0, 0);
                var kopie = prvky.ToList();
                var (x, y) = kresleni.Posun( generator, kopie );
                return (kopie, x, y);
            }
            finally
            {
                ZvyraznenyKlic = klic;
                RezimZabiracek = zab;
                PripravNacrt();
            }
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
