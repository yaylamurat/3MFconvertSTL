using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ThreeMfStl
{
    public sealed class MainForm : Form
    {
        readonly ListView files = new ListView();
        readonly TextBox folder = new TextBox();
        readonly ComboBox format = new ComboBox();
        readonly TextBox detail = new TextBox();
        readonly Label status = new Label();
        readonly ProgressBar progress = new ProgressBar();
        readonly Button add, remove, clear, browse, start, cancel, open;
        CancellationTokenSource cancellation;
        bool busy, closeAfterCancel;
        readonly Color accent = Color.FromArgb(0, 107, 94);

        public MainForm(string[] paths)
        {
            Text = "3MF STL Dönüştürücü";
            Font = new Font("Segoe UI", 10F);
            BackColor = Color.FromArgb(247, 249, 250);
            ForeColor = Color.FromArgb(27, 39, 46);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(940, 720);
            MinimumSize = new Size(790, 680);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AllowDrop = true;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28,22,28,22), ColumnCount = 1, RowCount = 9 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            Controls.Add(layout);

            var heading = new Panel { Dock = DockStyle.Fill };
            heading.Controls.Add(new Label { Text = ".3mf  →  .stl", Font = new Font("Segoe UI", 27F, FontStyle.Bold), ForeColor = accent, AutoSize = true, Location = new Point(0,0) });
            heading.Controls.Add(new Label { Text = "3B modellerinizi STL'ye dönüştürün. Dosyaları seçin veya bu pencereye sürükleyin.", AutoSize = true, Location = new Point(1,61) });
            layout.Controls.Add(heading,0,0);

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            add = MakeButton("Dosya &ekle…", 139);
            remove = MakeButton("Seçileni &kaldır", 146);
            clear = MakeButton("Listeyi &temizle", 145);
            toolbar.Controls.AddRange(new Control[] { add, remove, clear });
            layout.Controls.Add(toolbar,0,1);

            files.Dock = DockStyle.Fill;
            files.View = View.Details;
            files.FullRowSelect = true;
            files.HideSelection = false;
            files.ShowItemToolTips = true;
            files.GridLines = false;
            files.BackColor = Color.White;
            files.BorderStyle = BorderStyle.FixedSingle;
            files.AccessibleName = "Dönüştürülecek 3MF dosyaları";
            files.Columns.Add("Dosya",240);
            files.Columns.Add("Durum",170);
            files.Columns.Add("STL çıktısı",440);
            files.Resize += delegate { int w = Math.Max(600,files.ClientSize.Width-8); files.Columns[0].Width=(int)(w*.32); files.Columns[1].Width=(int)(w*.23); files.Columns[2].Width=w-files.Columns[0].Width-files.Columns[1].Width; };
            files.SelectedIndexChanged += delegate { if (files.SelectedItems.Count > 0) detail.Text = files.SelectedItems[0].ToolTipText; };
            files.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete && !busy) RemoveSelected(); };
            layout.Controls.Add(files,0,2);

            var output = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0,12,0,0) };
            output.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            output.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
            output.Controls.Add(new Label { Text = "Çıktı klasörü", AutoSize=true },0,0);
            folder.Dock = DockStyle.Fill;
            folder.AccessibleName = "Çıktı klasörü";
            folder.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "STL Ciktilari");
            output.Controls.Add(folder,0,1);
            browse = MakeButton("&Gözat…",107);
            browse.Dock = DockStyle.Fill;
            output.Controls.Add(browse,1,1);
            layout.Controls.Add(output,0,3);

            var options = new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=false, Padding=new Padding(0,7,0,0) };
            options.Controls.Add(new Label { Text="STL biçimi", AutoSize=true, Margin=new Padding(0,5,12,0) });
            format.DropDownStyle = ComboBoxStyle.DropDownList;
            format.AccessibleName = "STL çıktı biçimi";
            format.Width = 220;
            format.Items.AddRange(new object[] { "Binary — küçük dosya", "ASCII — metin dosyası" });
            format.SelectedIndex = 0;
            options.Controls.Add(format);
            layout.Controls.Add(options,0,4);

            layout.Controls.Add(new Label { Text="Çıktı ölçüsü: milimetre (mm). Renk, malzeme ve dilimleme ayarları STL'ye aktarılmaz.\nHer 3MF tek bir STL olur. Aynı adlı dosyalar korunur; yeni dosyaya numara eklenir.", Dock=DockStyle.Fill, ForeColor=Color.FromArgb(76,88,97), Font=new Font("Segoe UI",9F), AutoEllipsis=true },0,5);
            detail.ReadOnly = true;
            detail.Multiline = true;
            detail.ScrollBars = ScrollBars.Vertical;
            detail.Dock = DockStyle.Fill;
            detail.BackColor = Color.White;
            detail.AccessibleName = "İşlem ayrıntısı";
            detail.Text = "Hazır. Bir veya daha fazla .3mf dosyası ekleyin.";
            layout.Controls.Add(detail,0,6);
            progress.Dock = DockStyle.Fill;
            progress.Margin = new Padding(0,7,0,7);
            layout.Controls.Add(progress,0,7);

            var actions = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=4, RowCount=1 };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,136));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,93));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,151));
            status.Text = "0 dosya";
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.AutoEllipsis = true;
            actions.Controls.Add(status,0,0);
            open = MakeButton("Klasörü &aç",128);
            cancel = MakeButton("İ&ptal",85);
            cancel.Enabled = false;
            start = MakeButton("&Dönüştür",143);
            start.BackColor = accent; start.ForeColor = Color.White; start.FlatAppearance.BorderSize=0;
            actions.Controls.Add(open,1,0); actions.Controls.Add(cancel,2,0); actions.Controls.Add(start,3,0);
            layout.Controls.Add(actions,0,8);
            AcceptButton = start;

            add.Click += delegate
            {
                using (var dialog = new OpenFileDialog { Title="3MF dosyalarını seçin", Filter="3MF modelleri (*.3mf)|*.3mf", Multiselect=true })
                    if (dialog.ShowDialog(this) == DialogResult.OK) AddFiles(dialog.FileNames);
            };
            remove.Click += delegate { RemoveSelected(); };
            clear.Click += delegate { files.Items.Clear(); UpdateCount(); };
            browse.Click += delegate
            {
                using (var dialog = new FolderBrowserDialog { Description="STL dosyalarının kaydedileceği klasörü seçin", SelectedPath=folder.Text, ShowNewFolderButton=true })
                    if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text=dialog.SelectedPath;
            };
            open.Click += delegate
            {
                if (Directory.Exists(folder.Text)) Process.Start(new ProcessStartInfo("explorer.exe", "\""+Path.GetFullPath(folder.Text)+"\"") { UseShellExecute=true });
                else MessageBox.Show(this,"Çıktı klasörü henüz oluşturulmadı.",Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
            };
            start.Click += async delegate { await ConvertFiles(); };
            cancel.Click += delegate { if (cancellation != null) { cancellation.Cancel(); cancel.Enabled=false; status.Text="İptal ediliyor…"; } };
            DragEnter += delegate(object s, DragEventArgs e) { e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
            DragDrop += delegate(object s, DragEventArgs e) { if (!busy) AddFiles((string[])e.Data.GetData(DataFormats.FileDrop)); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (busy) { closeAfterCancel=true; cancellation.Cancel(); e.Cancel=true; status.Text="İşlem durduruluyor…"; }
            };
            AddFiles(paths);
        }

        Button MakeButton(string text, int width)
        {
            return new Button { Text=text, Width=width, Height=35, FlatStyle=FlatStyle.Flat, BackColor=Color.White, Margin=new Padding(0,0,8,0), Cursor=Cursors.Hand, UseVisualStyleBackColor=false };
        }

        internal void AddFiles(IEnumerable<string> paths)
        {
            if (busy) return;
            int rejected=0;
            foreach (string path in paths)
            {
                if (!String.Equals(Path.GetExtension(path),".3mf",StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) { rejected++; continue; }
                string full = Path.GetFullPath(path);
                if (files.Items.Cast<ListViewItem>().Any(i => String.Equals((string)i.Tag,full,StringComparison.OrdinalIgnoreCase))) continue;
                files.Items.Add(new ListViewItem(new string[] { Path.GetFileName(full), "Bekliyor", "—" }) { Tag=full, ToolTipText=full });
            }
            if (rejected>0) detail.Text=rejected+" dosya eklenmedi. Yalnızca mevcut .3mf dosyalarını seçin.";
            UpdateCount();
        }
        void RemoveSelected() { foreach (ListViewItem item in files.SelectedItems.Cast<ListViewItem>().ToList()) files.Items.Remove(item); UpdateCount(); }
        void UpdateCount() { status.Text=files.Items.Count+" dosya"; start.Enabled=files.Items.Count>0; }

        internal async Task ConvertFiles()
        {
            if (busy || files.Items.Count==0) return;
            string destination;
            try { destination=Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Text.Trim())); Directory.CreateDirectory(destination); folder.Text=destination; }
            catch (Exception ex) { MessageBox.Show(this,"Çıktı klasörü açılamadı: "+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error); return; }
            bool ascii=format.SelectedIndex==1;
            cancellation=new CancellationTokenSource();
            busy=true;
            foreach (Control control in new Control[] { add,remove,clear,browse,folder,format,start }) control.Enabled=false;
            cancel.Enabled=true;
            progress.Maximum=files.Items.Count; progress.Value=0;
            int success=0, failed=0;
            foreach (ListViewItem item in files.Items) { item.SubItems[1].Text="Bekliyor"; item.SubItems[2].Text="—"; item.ForeColor=ForeColor; }
            try
            {
                foreach (ListViewItem item in files.Items)
                {
                    if (cancellation.IsCancellationRequested) break;
                    item.SubItems[1].Text="Dönüştürülüyor…";
                    string input=(string)item.Tag;
                    string output=Path.Combine(destination,Path.GetFileNameWithoutExtension(input)+".stl");
                    status.Text=(progress.Value+1)+" / "+files.Items.Count+" dosya";
                    // A reporter belongs to this one file; late progress must not replace the final result.
                    bool reporting=true;
                    var reporter=new Progress<string>(message => { if (reporting && busy) detail.Text=Path.GetFileName(input)+" — "+message; });
                    try
                    {
                        ConversionResult result=await Task.Run(() => Converter.Convert(input,output,ascii,true,cancellation.Token,reporter));
                        success++;
                        item.SubItems[1].Text="Tamamlandı · "+result.Triangles.ToString("N0")+" üçgen";
                        item.SubItems[2].Text=result.OutputPath;
                        item.ForeColor=accent;
                        item.ToolTipText=input+Environment.NewLine+result.OutputPath+Environment.NewLine+String.Join(Environment.NewLine,result.Warnings);
                        detail.Text=item.ToolTipText;
                    }
                    catch (OperationCanceledException) { item.SubItems[1].Text="İptal edildi"; item.ToolTipText=input+" — İptal edildi; kısmi çıktı kaldırıldı."; break; }
                    catch (Exception ex)
                    {
                        failed++; item.SubItems[1].Text="Hata"; item.ForeColor=Color.FromArgb(167,37,45);
                        item.ToolTipText=input+Environment.NewLine+ex.Message; detail.Text=item.ToolTipText;
                    }
                    finally { reporting=false; }
                    progress.Value++;
                }
                status.Text=success+" başarılı · "+failed+" hata"+(cancellation.IsCancellationRequested ? " · İptal" : "");
                if (cancellation.IsCancellationRequested) detail.Text="İşlem iptal edildi. Tamamlanan STL dosyaları korundu. Ayrıntı için dosya satırını seçin.";
                else detail.Text=success+" dosya dönüştürüldü, "+failed+" dosyada hata oluştu. Ayrıntı için dosya satırını seçin.\r\nÇıktı: "+destination;
            }
            finally
            {
                busy=false; cancellation.Dispose(); cancellation=null;
                foreach (Control control in new Control[] { add,remove,clear,browse,folder,format,start }) control.Enabled=true;
                cancel.Enabled=false;
                if (closeAfterCancel) Close();
            }
        }
    }
}
