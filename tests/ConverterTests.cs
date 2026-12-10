using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ThreeMfStl;

internal static class ConverterTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
    static readonly string Work = Path.Combine(Root,"build","test-"+Guid.NewGuid().ToString("N"));
    const string Ns = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
    const string Prod = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";
    const string Rel = "http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel";
    static int passed, failed, index;
    static readonly string CubeMesh = MakeCube();
    static string Object(string mesh, int id=1) { return "<object id='"+id+"' type='model'>"+mesh+"</object>"; }
    static string Model(string objects, string items="<item objectid='1'/>", string extra="")
    { return "<model xmlns='"+Ns+"' xmlns:p='"+Prod+"' "+extra+"><resources>"+objects+"</resources><build>"+items+"</build></model>"; }
    static string Package(string xml, string main="3D/3dmodel.model", Dictionary<string,string> extras=null, string target=null)
    {
        string path=Path.Combine(Work,"model-"+(index++)+".3mf");
        using (var zip=ZipFile.Open(path,ZipArchiveMode.Create))
        {
            Entry(zip,"[Content_Types].xml","<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='model' ContentType='application/vnd.ms-package.3dmanufacturing-3dmodel+xml'/></Types>");
            Entry(zip,"_rels/.rels","<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rel0' Type='"+Rel+"' Target='"+(target ?? "/"+main)+"'/></Relationships>");
            Entry(zip,main,xml);
            if (extras!=null) foreach(var entry in extras) Entry(zip,entry.Key,entry.Value);
        }
        return path;
    }
    static void Entry(ZipArchive zip,string path,string text) { using(var writer=new StreamWriter(zip.CreateEntry(path).Open(),new UTF8Encoding(false))) writer.Write(text); }
    static string MakeCube()
    {
        int[,] vertices={{0,0,0},{20,0,0},{20,20,0},{0,20,0},{0,0,20},{20,0,20},{20,20,20},{0,20,20}};
        int[,] triangles={{0,2,1},{0,3,2},{4,5,6},{4,6,7},{0,1,5},{0,5,4},{1,2,6},{1,6,5},{2,3,7},{2,7,6},{3,0,4},{3,4,7}};
        var b=new StringBuilder("<mesh><vertices>");
        for(int i=0;i<8;i++) b.AppendFormat(CultureInfo.InvariantCulture,"<vertex x='{0}' y='{1}' z='{2}'/>",vertices[i,0],vertices[i,1],vertices[i,2]);
        b.Append("</vertices><triangles>");
        for(int i=0;i<12;i++) b.AppendFormat(CultureInfo.InvariantCulture,"<triangle v1='{0}' v2='{1}' v3='{2}'/>",triangles[i,0],triangles[i,1],triangles[i,2]);
        return b.Append("</triangles></mesh>").ToString();
    }
    static ConversionResult Convert(string source,bool ascii=false,string output=null,bool unique=false,CancellationToken token=default(CancellationToken),IProgress<string> progress=null)
    { return Converter.Convert(source,output ?? Path.Combine(Work,"out-"+(index++)+".stl"),ascii,unique,token,progress); }
    static void Check(bool condition,string message="Assertion failed") { if(!condition) throw new Exception(message); }
    static void Near(double a,double b) { Check(Math.Abs(a-b)<Math.Max(.0001,Math.Abs(b)*.00001),a+" != "+b); }
    sealed class Stl
    {
        public int Count;
        public double Volume;
        public double[] Min={double.MaxValue,double.MaxValue,double.MaxValue},Max={double.MinValue,double.MinValue,double.MinValue};
        public readonly List<double[]> Vertices=new List<double[]>();
    }
    // Independent reader: verify byte count, normals, triangle winding, bounds and signed volume.
    static Stl Read(string path)
    {
        var stl=new Stl();
        using(var reader=new BinaryReader(File.OpenRead(path)))
        {
            reader.ReadBytes(80); stl.Count=reader.ReadInt32();
            Check(reader.BaseStream.Length==84L+50L*stl.Count,"STL byte count");
            for(int i=0;i<stl.Count;i++)
            {
                var normal=new double[]{reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()};
                var v=new double[3][];
                for(int j=0;j<3;j++)
                {
                    v[j]=new double[]{reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()}; stl.Vertices.Add(v[j]);
                    for(int k=0;k<3;k++) { stl.Min[k]=Math.Min(stl.Min[k],v[j][k]); stl.Max[k]=Math.Max(stl.Max[k],v[j][k]); }
                }
                reader.ReadUInt16();
                double[] ab=Sub(v[1],v[0]), ac=Sub(v[2],v[0]), cross=Cross(ab,ac);
                double norm=Math.Sqrt(cross.Sum(n=>n*n));
                if(norm>0) for(int k=0;k<3;k++) Near(normal[k],cross[k]/norm);
                stl.Volume+=Dot(v[0],Cross(v[1],v[2]))/6;
            }
        }
        return stl;
    }
    static double[] Sub(double[] a,double[] b) { return new[]{a[0]-b[0],a[1]-b[1],a[2]-b[2]}; }
    static double[] Cross(double[] a,double[] b) { return new[]{a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]}; }
    static double Dot(double[] a,double[] b) { return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]; }
    static void Reject(string xml,string expected)
    {
        string output=Path.Combine(Work,"reject-"+(index++)+".stl");
        try { Convert(Package(xml),output:output); throw new Exception("Expected rejection"); }
        catch(InvalidDataException ex) { Check(ex.Message.IndexOf(expected,StringComparison.OrdinalIgnoreCase)>=0,ex.Message); }
        Check(!File.Exists(output),"Partial STL left behind");
        Check(!Directory.GetFiles(Work,"*.tmp").Any(),"Temporary file left behind");
    }
    static void Test(string name,Action test)
    { try { test(); passed++; Console.WriteLine("PASS "+name); } catch(Exception ex) { failed++; Console.WriteLine("FAIL "+name+" :: "+ex); } }

    [STAThread]
    static int Main(string[] args)
    {
        Directory.CreateDirectory(Work);
        if(args.Contains("--ui")) return RunUi();
        Test("20mm cube, binary structure, bounds, winding and volume",()=>{
            string input=Package(Model(Object(CubeMesh)));
            var stl=Read(Convert(input).OutputPath); Check(stl.Count==12); Near(stl.Volume,8000);
            for(int k=0;k<3;k++) { Near(stl.Min[k],0); Near(stl.Max[k],20); }
            Directory.CreateDirectory(Path.Combine(Root,"samples")); File.Copy(input,Path.Combine(Root,"samples","20mm-kup.3mf"),true);
        });
        Test("ASCII syntax and float coordinates",()=>{
            string input=Package(Model(Object(CubeMesh)));
            string[] lines=File.ReadAllLines(Convert(input,true).OutputPath);
            Check(lines[0]=="solid ThreeMfStl_mm" && lines.Last()=="endsolid ThreeMfStl_mm");
            Check(lines.Count(l=>l.Trim().StartsWith("facet normal"))==12);
            var actual=lines.Where(l=>l.Trim().StartsWith("vertex ")).Select(l=>l.Trim().Substring(7).Split(' ').Select(n=>Double.Parse(n,CultureInfo.InvariantCulture)).ToArray()).ToList();
            var expected=Read(Convert(input).OutputPath).Vertices; Check(actual.Count==expected.Count);
            for(int i=0;i<actual.Count;i++) for(int k=0;k<3;k++) Near(actual[i][k],expected[i][k]);
        });
        foreach(var pair in new Dictionary<string,double>{{"micron",.001},{"millimeter",1},{"centimeter",10},{"inch",25.4},{"foot",304.8},{"meter",1000}})
        {
            var unit=pair;
            Test("Unit "+unit.Key,()=>{
                var stl=Read(Convert(Package(Model(Object(CubeMesh),extra:"unit='"+unit.Key+"'"))).OutputPath);
                Near(stl.Max[0],20*unit.Value);
            });
        }
        Test("Unit scaling includes translation",()=>{
            var s=Read(Convert(Package(Model(Object(CubeMesh),"<item objectid='1' transform='1 0 0 0 1 0 0 0 1 5 0 0'/>","unit='centimeter'"))).OutputPath);
            Near(s.Min[0],50); Near(s.Max[0],250);
        });
        Test("Nested noncommuting component and build transforms",()=>{
            string objects=Object(CubeMesh)+"<object id='2'><components><component objectid='1' transform='1 0 0 0 1 0 0 0 1 3 0 0'/></components></object><object id='3'><components><component objectid='2' transform='2 0 0 0 2 0 0 0 2 0 0 0'/></components></object>";
            var s=Read(Convert(Package(Model(objects,"<item objectid='3' transform='0 1 0 -1 0 0 0 0 1 10 20 0'/>"))).OutputPath);
            Near(s.Min[0],-30); Near(s.Max[0],10); Near(s.Min[1],26); Near(s.Max[1],66); Near(s.Volume,64000);
        });
        Test("Mirroring preserves outward winding",()=>{
            var s=Read(Convert(Package(Model(Object(CubeMesh),"<item objectid='1' transform='-1 0 0 0 1 0 0 0 1 0 0 0'/>"))).OutputPath);
            Near(s.Min[0],-20); Near(s.Max[0],0); Near(s.Volume,8000);
        });
        Test("Only build objects exported; repeated instances retained",()=>{
            var s=Read(Convert(Package(Model(Object(CubeMesh)+Object(CubeMesh,2),"<item objectid='1'/><item objectid='1' transform='1 0 0 0 1 0 0 0 1 50 0 0'/>"))).OutputPath);
            Check(s.Count==24); Near(s.Max[0],70);
        });
        Test("Nonprintable build entries skipped",()=>{
            var s=Read(Convert(Package(Model(Object(CubeMesh),"<item objectid='1'/><item objectid='1' printable='false'/>"))).OutputPath); Check(s.Count==12);
        });
        Test("Support and surface geometry retained",()=>{
            foreach(string type in new[]{"support","solidsupport","surface"}) {
                var result=Convert(Package(Model(Object(CubeMesh).Replace("type='model'","type='"+type+"'"))));
                Check(Read(result.OutputPath).Count==12); Check(result.Warnings.Count==1);
            }
        });
        Test("Other objects cannot be manufactured",()=>Reject(Model(Object(CubeMesh).Replace("type='model'","type='other'")),"nesne türü"));
        Test("OPC root relationship supports nondefault path",()=>{
            var s=Read(Convert(Package(Model(Object(CubeMesh)),"custom/main.model")).OutputPath); Check(s.Count==12);
        });
        Test("Production cross-model component",()=>{
            string main=Model("<object id='7'><components><component objectid='1' p:path='/3D/Objects/part.model' transform='1 0 0 0 1 0 0 0 1 30 0 0'/></components></object>","<item objectid='7'/>","requiredextensions='p'");
            var s=Read(Convert(Package(main,extras:new Dictionary<string,string>{{"3D/Objects/part.model",Model(Object(CubeMesh),"")}})).OutputPath);
            Check(s.Count==12); Near(s.Min[0],30); Near(s.Max[0],50);
        });
        Test("Production cross-model build and child unit",()=>{
            string main=Model("","<item objectid='1' p:path='/3D/Objects/part.model' transform='1 0 0 0 1 0 0 0 1 10 0 0'/>","requiredextensions='p'");
            var s=Read(Convert(Package(main,extras:new Dictionary<string,string>{{"3D/Objects/part.model",Model(Object(CubeMesh),"","unit='centimeter'")}})).OutputPath);
            Near(s.Min[0],10); Near(s.Max[0],210);
        });
        Test("Turkish locale uses invariant numbers",()=>{
            var old=Thread.CurrentThread.CurrentCulture;
            try { Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("tr-TR"); var s=Read(Convert(Package(Model(Object(CubeMesh),"<item objectid='1' transform='1 0 0 0 1 0 0 0 1 1.5 0 0'/>"))).OutputPath); Near(s.Min[0],1.5); }
            finally { Thread.CurrentThread.CurrentCulture=old; }
        });
        Test("Existing output preserved and numbered",()=>{
            string input=Package(Model(Object(CubeMesh))), output=Path.Combine(Work,"mevcut.stl"); File.WriteAllText(output,"keep");
            string actual=Convert(input,output:output,unique:true).OutputPath; Check(actual.EndsWith("mevcut (1).stl")); Check(File.ReadAllText(output)=="keep");
            try { Convert(input,output:output); throw new Exception("Overwrite allowed"); } catch(IOException) { }
        });
        Test("Turkish and space-containing paths",()=>{
            string dir=Path.Combine(Work,"Türkçe klasör ıİğşçöü"); Directory.CreateDirectory(dir);
            string input=Path.Combine(dir,"ölçü 20.3mf"); File.Copy(Package(Model(Object(CubeMesh))),input);
            Check(Read(Convert(input,output:Path.Combine(dir,"çıktı.stl")).OutputPath).Count==12);
        });
        Test("Invalid triangle rolls back all output",()=>Reject(Model(Object(CubeMesh.Replace("v1='0' v2='2' v3='1'","v1='999' v2='2' v3='1'"))),"köşe"));
        Test("Missing object rejected",()=>Reject(Model(Object(CubeMesh),"<item objectid='999'/>"),"bulunamadı"));
        Test("Cycles rejected",()=>Reject(Model("<object id='1'><components><component objectid='1'/></components></object>"),"Döngüsel"));
        Test("Unknown required extension rejected",()=>Reject(Model(Object(CubeMesh),extra:"xmlns:q='urn:unknown' requiredextensions='q'"),"zorunlu"));
        Test("Unknown unit rejected",()=>Reject(Model(Object(CubeMesh),extra:"unit='yard'"),"birimi"));
        Test("NaN rejected",()=>Reject(Model(Object(CubeMesh.Replace("x='20'","x='NaN'"))),"sayısal"));
        Test("STL float overflow rejected",()=>Reject(Model(Object(CubeMesh.Replace("x='20'","x='1e100'"))),"sayı aralığı"));
        Test("Malformed transform rejected",()=>Reject(Model(Object(CubeMesh),"<item objectid='1' transform='1 2'/>"),"12 sayı"));
        Test("Singular transform rejected",()=>Reject(Model(Object(CubeMesh),"<item objectid='1' transform='0 0 0 0 0 0 0 0 0 0 0 0'/>"),"tekil"));
        Test("Empty build rejected",()=>Reject(Model(Object(CubeMesh),""),"boş"));
        Test("DTD and XML entities rejected",()=>Reject("<!DOCTYPE model [<!ENTITY x SYSTEM 'file:///C:/Windows/win.ini'>]>"+Model(Object(CubeMesh)),"XML"));
        Test("Package traversal rejected",()=>{
            string input=Package(Model(Object(CubeMesh)),target:"../../outside.model");
            try { Convert(input); throw new Exception("Traversal allowed"); } catch(InvalidDataException ex) { Check(ex.Message.Contains("Paket dışına")); }
        });
        Test("Malformed ZIP rejected",()=>{
            string input=Path.Combine(Work,"bozuk.3mf"); File.WriteAllText(input,"not zip");
            try { Convert(input); throw new Exception("Bad ZIP accepted"); } catch(InvalidDataException) { }
        });
        Test("Duplicate ZIP paths rejected",()=>{
            string input=Package(Model(Object(CubeMesh))); using(var z=ZipFile.Open(input,ZipArchiveMode.Update)) Entry(z,"3D/3dmodel.model","duplicate");
            try { Convert(input); throw new Exception("Duplicate allowed"); } catch(InvalidDataException ex) { Check(ex.Message.Contains("yinelenen")); }
        });
        Test("Cancellation before conversion",()=>{
            var c=new CancellationTokenSource(); c.Cancel();
            try { Convert(Package(Model(Object(CubeMesh))),token:c.Token); throw new Exception("Not canceled"); } catch(OperationCanceledException) { }
            Check(!Directory.GetFiles(Work,"*.tmp").Any());
        });
        Test("Cancellation while writing removes partial file",()=>{
            string mesh=CubeMesh.Replace("</triangles>",String.Concat(Enumerable.Repeat("<triangle v1='0' v2='2' v3='1'/>",5000))+"</triangles>");
            var c=new CancellationTokenSource(); string output=Path.Combine(Work,"cancel.stl");
            try { Convert(Package(Model(Object(mesh))),output:output,token:c.Token,progress:new Reporter(m=>{ if(m.Contains("üçgen")) c.Cancel(); })); throw new Exception("Not canceled"); } catch(OperationCanceledException) { }
            Check(!File.Exists(output)); Check(!Directory.GetFiles(Work,"*.tmp").Any());
        });
        Console.WriteLine("RESULT "+passed+" passed, "+failed+" failed");
        return failed==0 ? 0 : 1;
    }
    sealed class Reporter : IProgress<string> { readonly Action<string> action; public Reporter(Action<string> a){action=a;} public void Report(string text){action(text);} }
    static T Field<T>(MainForm form,string name) { return (T)typeof(MainForm).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form); }
    static int RunUi()
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        var form=new MainForm(new string[0]);
        form.Shown+=async delegate
        {
            try
            {
                string input=Package(Model(Object(CubeMesh))), bad=Path.Combine(Work,"broken.3mf"); File.WriteAllText(bad,"invalid");
                form.AddFiles(new[]{input,input,"missing.txt",bad});
                Check(Field<ListView>(form,"files").Items.Count==2,"UI duplicate/file filter");
                Check(Field<ComboBox>(form,"format").Text.Contains("Binary"),"UI default format text");
                string output=Path.Combine(Work,"UI output"); Field<TextBox>(form,"folder").Text=output;
                Capture(form,"ui-ready.png");
                await form.ConvertFiles();
                Check(Directory.GetFiles(output,"*.stl").Length==1,"UI batch output");
                Check(Field<ListView>(form,"files").Items[1].SubItems[1].Text=="Hata","UI handles bad file and completes");
                Check(Field<Label>(form,"status").Text.Contains("1 başarılı"),"UI final count");
                Field<ComboBox>(form,"format").SelectedIndex=1;
                await form.ConvertFiles();
                Check(Directory.GetFiles(output,"*.stl").Length==2,"UI ASCII and collision");
                Check(File.ReadAllText(Path.Combine(output,Path.GetFileNameWithoutExtension(input)+" (1).stl")).StartsWith("solid"));
                Capture(form,"ui-completed.png");
                form.Size=form.MinimumSize; await Task.Delay(100); Capture(form,"ui-minimum.png");
                Console.WriteLine("UI PASS: selection, batch conversion, invalid file, ASCII, collisions, minimum layout");
            }
            catch(Exception ex) { failed++; Console.WriteLine("UI FAIL: "+ex); }
            finally { form.Close(); }
        };
        Application.Run(form); return failed==0 ? 0 : 1;
    }
    static void Capture(Form form,string name)
    {
        form.Refresh();
        using(var bitmap=new Bitmap(form.Width,form.Height)) { form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size)); bitmap.Save(Path.Combine(Root,"build",name)); }
    }
}
