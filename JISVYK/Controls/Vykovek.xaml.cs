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
            pageBase.F201 = pageBase.F224 = pageBase.FDA01 = pageBase.FDA01Z = "";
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
            NaplnPanel();
            NaplnMrizku();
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
        /// <summary> hrubovaci nacrt (VFP tmq.fhrub - normy skupiny HRUB1) - volani z VME18 zatim nepredava </summary>
        public bool Hrubovaci { get; set; }

        /// <summary> nacteny vykovek </summary>
        public VykovekUtility.Vykovek Data { get; private set; }
        /// <summary> radky mrizky modulu </summary>
        public List<RadekMrizky> Radky { get; private set; }
        /// <summary> klic modulu zvyrazneneho v nacrtu (VFP VME19_MODUL_HIGLIGHT, tmq.fclrhigh) </summary>
        public string ZvyraznenyKlic { get; set; } = "";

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
                ZvyraznenyKlic = "";
                Data = VykovekUtility.Vykovek.Nacti( F201, F224, FDA01, FDA01Z );
                if (Data != null)
                {
                    Data.Otazka = s => Msg.YesNo( s, "Výkovek" );
                    Data.Zprava = s => Msg.Ok( s );
                    Data.Zmeneno = false;
                    PripravNacrt();
                }
                Radky = Data?.RadkyMrizky();
                Zahlavi();
                if (Data != null && Data.Hlavicka.F224.Length == 0)
                    Stav = "Výkovek nenalezen (zadejte provedení FDA01, BČ F201 nebo výkres F224).";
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
            Nadpis = oprava ? "VÝKOVEK" : "VYTVÁŘENÍ VÝKOVKU";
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
            foreach (Modul m in kopie)
                m.FColor = ZvyraznenyKlic.Length > 0 && m.FKey == ZvyraznenyKlic ? BarvaZvyrazneni : 0;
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
