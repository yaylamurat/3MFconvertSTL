using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace ThreeMfStl
{
    public sealed class ConversionResult
    {
        public string OutputPath;
        public uint Triangles;
        public readonly List<string> Warnings = new List<string>();
    }

    public static class Converter
    {
        internal const string Core = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
        internal const string Production = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";
        const string ModelRelation = "http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel";
        const long MaxXml = 128L * 1024 * 1024;
        const uint MaxTriangles = 10000000;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        struct Point
        {
            public double X, Y, Z;
            public Point(double x, double y, double z) { X = x; Y = y; Z = z; }
        }

        sealed class Matrix
        {
            public double[] M;
            public Matrix(double[] m) { M = m; }
            public static Matrix Identity { get { return new Matrix(new double[] { 1,0,0, 0,1,0, 0,0,1, 0,0,0 }); } }
            public Point Apply(Point p)
            {
                return new Point(p.X*M[0]+p.Y*M[3]+p.Z*M[6]+M[9],
                    p.X*M[1]+p.Y*M[4]+p.Z*M[7]+M[10], p.X*M[2]+p.Y*M[5]+p.Z*M[8]+M[11]);
            }
            // Row vectors: child transform is applied before its parent transform.
            public Matrix Then(Matrix parent)
            {
                double[] r = new double[12];
                for (int i=0; i<4; i++)
                    for (int j=0; j<3; j++)
                        r[i*3+j] = M[i*3]*parent.M[j]+M[i*3+1]*parent.M[3+j]+M[i*3+2]*parent.M[6+j]+(i==3 ? parent.M[9+j] : 0);
                return new Matrix(r);
            }
            public double Determinant
            {
                get { return M[0]*(M[4]*M[8]-M[5]*M[7])-M[1]*(M[3]*M[8]-M[5]*M[6])+M[2]*(M[3]*M[7]-M[4]*M[6]); }
            }
        }

        sealed class Model
        {
            public string Path;
            public XElement Root;
            public double Unit;
            public Dictionary<int, XElement> Objects;
        }

        sealed class Package
        {
            public CancellationToken Token;
            public ConversionResult Result;
            public readonly Dictionary<string, ZipArchiveEntry> Entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, Model> Models = new Dictionary<string, Model>(StringComparer.OrdinalIgnoreCase);
            public long LoadedXml;
            public long Visits;

            public XElement ReadXml(string path)
            {
                Token.ThrowIfCancellationRequested();
                ZipArchiveEntry entry;
                if (!Entries.TryGetValue(path, out entry)) throw Bad("Paket içinde dosya bulunamadı: " + path);
                LoadedXml += entry.Length;
                if (entry.Length > MaxXml || LoadedXml > 4*MaxXml) throw Bad("Model çok büyük: XML parçası sınırı 128 MB, toplam sınır 512 MB.");
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxXml };
                using (var stream = entry.Open())
                using (var reader = XmlReader.Create(stream, settings)) return XElement.Load(reader);
            }

            public void Warn(string warning)
            {
                if (!Result.Warnings.Contains(warning)) Result.Warnings.Add(warning);
            }

            public Model Load(string path)
            {
                Model model;
                if (Models.TryGetValue(path, out model)) return model;
                XElement root = ReadXml(path);
                XNamespace ns = Core;
                if (root.Name != ns+"model") throw Bad("Desteklenmeyen model XML biçimi: " + path);
                foreach (string prefix in Words((string)root.Attribute("requiredextensions")))
                {
                    XNamespace extension = root.GetNamespaceOfPrefix(prefix);
                    if (extension == null || extension.NamespaceName != Production)
                        throw Bad("Bu dosya desteklenmeyen zorunlu bir 3MF uzantısı kullanıyor: " + prefix);
                }
                if (Words((string)root.Attribute("recommendedextensions")).Length > 0)
                    Warn("Önerilen 3MF uzantıları STL'ye aktarılmaz; çıktı geometrisini kontrol edin.");
                if (root.Descendants().Any(e => e.Name.LocalName == "alternatives" || e.Name.LocalName == "encryptedcontent"))
                    throw Bad("Alternatif veya şifreli geometri desteklenmiyor. Kaynak programdan standart 3MF dışa aktarın.");
                double unit;
                switch ((string)root.Attribute("unit") ?? "millimeter")
                {
                    case "micron": unit = .001; break;
                    case "millimeter": unit = 1; break;
                    case "centimeter": unit = 10; break;
                    case "inch": unit = 25.4; break;
                    case "foot": unit = 304.8; break;
                    case "meter": unit = 1000; break;
                    default: throw Bad("Bilinmeyen model ölçü birimi.");
                }
                XElement resources = root.Element(ns+"resources");
                if (resources == null) throw Bad("Modelin resources bölümü eksik.");
                var objects = new Dictionary<int, XElement>();
                foreach (XElement obj in resources.Elements(ns+"object"))
                {
                    int id = Integer(obj, "id");
                    if (id <= 0 || objects.ContainsKey(id)) throw Bad("Geçersiz veya yinelenen nesne kimliği.");
                    objects.Add(id, obj);
                }
                model = new Model { Path = path, Root = root, Unit = unit, Objects = objects };
                Models.Add(path, model);
                return model;
            }
        }

        public static ConversionResult Convert(string input, string output, bool ascii, bool uniqueName, CancellationToken token, IProgress<string> progress)
        {
            input = Path.GetFullPath(input);
            output = Path.GetFullPath(output);
            if (!String.Equals(Path.GetExtension(input), ".3mf", StringComparison.OrdinalIgnoreCase)) throw Bad("Bir .3mf dosyası seçin.");
            if (!String.Equals(Path.GetExtension(output), ".stl", StringComparison.OrdinalIgnoreCase)) throw Bad("Çıktı uzantısı .stl olmalıdır.");
            string directory = Path.GetDirectoryName(output);
            if (!Directory.Exists(directory)) throw Bad("Çıktı klasörü bulunamadı.");
            if (!uniqueName && File.Exists(output)) throw new IOException("Çıktı zaten var; mevcut dosyanın üzerine yazılmadı.");
            string temp = Path.Combine(directory, ".3mfstl-" + Guid.NewGuid().ToString("N") + ".tmp");
            var result = new ConversionResult();
            try
            {
                using (FileStream source = File.Open(input, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var zip = new ZipArchive(source, ZipArchiveMode.Read))
                using (FileStream target = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    var package = new Package { Token = token, Result = result };
                    if (zip.Entries.Count > 20000) throw Bad("Paket çok fazla dosya içeriyor (en fazla 20.000).");
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        token.ThrowIfCancellationRequested();
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                        string key = PartPath(entry.FullName, "");
                        if (package.Entries.ContainsKey(key)) throw Bad("Paket içinde yinelenen dosya yolu var.");
                        package.Entries.Add(key, entry);
                    }
                    Report(progress, "Model okunuyor…");
                    string rootPath = FindRoot(package);
                    Model root = package.Load(rootPath);
                    XNamespace ns = Core;
                    XElement build = root.Root.Element(ns+"build");
                    if (build == null || !build.Elements(ns+"item").Any()) throw Bad("Üretilecek nesne bulunamadı: build bölümü boş.");
                    Action<Point, Point, Point> write;
                    var binary = new BinaryWriter(target, Encoding.ASCII, true);
                    var text = new StreamWriter(target, new UTF8Encoding(false), 65536, true);
                    if (ascii) text.WriteLine("solid ThreeMfStl_mm");
                    else
                    {
                        byte[] header = new byte[80];
                        Encoding.ASCII.GetBytes("3MF STL | coordinates in millimeters").CopyTo(header, 0);
                        binary.Write(header); binary.Write((uint)0);
                    }
                    write = delegate(Point a, Point b, Point c)
                    {
                        if (result.Triangles >= MaxTriangles) throw Bad("Çıktı 10 milyon üçgen sınırını aşıyor.");
                        // STL stores float32 coordinates; compute normals from those exact coordinates.
                        a = FloatPoint(a); b = FloatPoint(b); c = FloatPoint(c);
                        Point ab = new Point(b.X-a.X, b.Y-a.Y, b.Z-a.Z);
                        Point ac = new Point(c.X-a.X, c.Y-a.Y, c.Z-a.Z);
                        Point n = new Point(ab.Y*ac.Z-ab.Z*ac.Y, ab.Z*ac.X-ab.X*ac.Z, ab.X*ac.Y-ab.Y*ac.X);
                        double length = Math.Sqrt(n.X*n.X+n.Y*n.Y+n.Z*n.Z);
                        if (length == 0) package.Warn("Sıfır alanlı üçgenler var; kaynak modelin ağını kontrol edin.");
                        else n = new Point(n.X/length, n.Y/length, n.Z/length);
                        if (ascii)
                        {
                            text.WriteLine("  facet normal " + Format(n));
                            text.WriteLine("    outer loop");
                            text.WriteLine("      vertex " + Format(a));
                            text.WriteLine("      vertex " + Format(b));
                            text.WriteLine("      vertex " + Format(c));
                            text.WriteLine("    endloop\n  endfacet");
                        }
                        else { WritePoint(binary, n); WritePoint(binary, a); WritePoint(binary, b); WritePoint(binary, c); binary.Write((ushort)0); }
                        result.Triangles++;
                        if ((result.Triangles & 4095) == 0)
                        {
                            token.ThrowIfCancellationRequested();
                            Report(progress, result.Triangles.ToString("N0") + " üçgen yazıldı…");
                        }
                    };
                    foreach (XElement item in build.Elements(ns+"item"))
                    {
                        token.ThrowIfCancellationRequested();
                        string printable = (string)item.Attribute("printable") ?? "1";
                        if (printable == "0" || printable == "false") continue;
                        if (printable != "1" && printable != "true") throw Bad("Geçersiz printable değeri.");
                        Model owner = ReferenceModel(package, root, item, rootPath);
                        Matrix transform = ParseMatrix((string)item.Attribute("transform"));
                        // Convert the root coordinate system to millimeters, including translations.
                        transform = transform.Then(new Matrix(new double[] {root.Unit,0,0, 0,root.Unit,0, 0,0,root.Unit, 0,0,0}));
                        if (owner.Unit != root.Unit) transform = UnitRatio(owner.Unit/root.Unit).Then(transform);
                        Emit(package, owner, Integer(item, "objectid"), transform, new HashSet<string>(), write, rootPath);
                    }
                    if (result.Triangles == 0) throw Bad("Dönüştürülebilecek üçgen bulunamadı.");
                    if (ascii) { text.WriteLine("endsolid ThreeMfStl_mm"); text.Flush(); }
                    else { binary.Flush(); target.Position = 80; binary.Write(result.Triangles); binary.Flush(); }
                    text.Dispose(); binary.Dispose();
                    target.Flush(true);
                }
                token.ThrowIfCancellationRequested();
                result.OutputPath = Commit(temp, output, uniqueName);
                return result;
            }
            catch (InvalidDataException ex) { throw Bad("3MF paketi okunamadı. " + ex.Message); }
            catch (XmlException ex) { throw Bad("Model XML verisi geçersiz. " + ex.Message); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        static Matrix UnitRatio(double ratio) { return new Matrix(new double[] {ratio,0,0, 0,ratio,0, 0,0,ratio, 0,0,0}); }

        static string Commit(string temp, string output, bool unique)
        {
            for (int i=0; i<100000; i++)
            {
                string candidate = i == 0 ? output : Path.Combine(Path.GetDirectoryName(output), Path.GetFileNameWithoutExtension(output) + " (" + i + ").stl");
                try { File.Move(temp, candidate); return candidate; }
                catch (IOException) { if (!unique || !File.Exists(candidate)) throw; }
            }
            throw new IOException("Boş bir çıktı dosya adı bulunamadı.");
        }

        static string FindRoot(Package package)
        {
            XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
            if (!package.Entries.ContainsKey("_rels/.rels")) throw Bad("3MF paket ilişkileri (_rels/.rels) eksik.");
            XElement relationships = package.ReadXml("_rels/.rels");
            var roots = relationships.Elements(rel+"Relationship").Where(e => (string)e.Attribute("Type") == ModelRelation).ToList();
            if (roots.Count != 1) throw Bad("Paket tam olarak bir kök model içermelidir.");
            if (String.Equals((string)roots[0].Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase)) throw Bad("Harici model bağlantıları desteklenmiyor.");
            string target = (string)roots[0].Attribute("Target");
            if (String.IsNullOrWhiteSpace(target)) throw Bad("Kök model yolu eksik.");
            return PartPath(target, "");
        }

        static Model ReferenceModel(Package package, Model current, XElement reference, string rootPath)
        {
            string path = (string)reference.Attribute(XName.Get("path", Production));
            if (String.IsNullOrEmpty(path)) return current;
            if (!String.Equals(current.Path, rootPath, StringComparison.OrdinalIgnoreCase)) throw Bad("Alt model içinden başka model dosyasına başvuru desteklenmiyor.");
            return package.Load(PartPath(path, current.Path));
        }

        static void Emit(Package package, Model model, int id, Matrix matrix, HashSet<string> stack, Action<Point, Point, Point> write, string rootPath)
        {
            package.Token.ThrowIfCancellationRequested();
            if (++package.Visits > 1000000) throw Bad("Nesne başvurusu sınırı aşıldı.");
            string key = model.Path + "#" + id.ToString(Inv);
            if (stack.Count >= 128 || !stack.Add(key)) throw Bad("Döngüsel veya çok derin bileşen başvurusu.");
            try
            {
                XElement obj;
                if (!model.Objects.TryGetValue(id, out obj)) throw Bad("Başvurulan nesne bulunamadı: " + id);
                string type = (string)obj.Attribute("type") ?? "model";
                if (type != "model" && type != "support" && type != "solidsupport" && type != "surface")
                    throw Bad("Desteklenmeyen nesne türü üretim listesinde kullanılmış: " + type);
                if (type != "model") package.Warn("Destek/yüzey nesneleri üçgen ağ olarak aktarıldı; STL nesne türünü saklamaz.");
                XNamespace ns = Core;
                XElement mesh = obj.Element(ns+"mesh"), components = obj.Element(ns+"components");
                if ((mesh == null) == (components == null)) throw Bad("Nesne mesh veya components bölümlerinden birini içermelidir.");
                if (components != null)
                {
                    foreach (XElement component in components.Elements(ns+"component"))
                    {
                        Model child = ReferenceModel(package, model, component, rootPath);
                        Matrix local = ParseMatrix((string)component.Attribute("transform"));
                        if (child.Unit != model.Unit) local = UnitRatio(child.Unit/model.Unit).Then(local);
                        Emit(package, child, Integer(component, "objectid"), local.Then(matrix), stack, write, rootPath);
                    }
                    return;
                }
                XElement vertices = mesh.Element(ns+"vertices"), triangles = mesh.Element(ns+"triangles");
                if (vertices == null || triangles == null) throw Bad("Köşe veya üçgen verisi eksik.");
                var points = new List<Point>();
                foreach (XElement v in vertices.Elements(ns+"vertex"))
                {
                    if ((points.Count & 4095) == 0) package.Token.ThrowIfCancellationRequested();
                    points.Add(new Point(Number(v, "x"), Number(v, "y"), Number(v, "z")));
                }
                double determinant = matrix.Determinant;
                if (Double.IsNaN(determinant) || Double.IsInfinity(determinant) || determinant == 0) throw Bad("Geçersiz veya tekil dönüşüm matrisi.");
                foreach (XElement triangle in triangles.Elements(ns+"triangle"))
                {
                    int a = Integer(triangle, "v1"), b = Integer(triangle, "v2"), c = Integer(triangle, "v3");
                    if (a < 0 || b < 0 || c < 0 || a >= points.Count || b >= points.Count || c >= points.Count) throw Bad("Üçgen geçersiz bir köşe numarası içeriyor.");
                    if (determinant < 0) { int swap = b; b = c; c = swap; }
                    write(matrix.Apply(points[a]), matrix.Apply(points[b]), matrix.Apply(points[c]));
                }
                // shortcut: triangle shells are preserved; overlapping solids are not Boolean-unioned or repaired.
            }
            finally { stack.Remove(key); }
        }

        static Matrix ParseMatrix(string value)
        {
            if (value == null) return Matrix.Identity;
            string[] parts = Words(value);
            if (parts.Length != 12) throw Bad("Dönüşüm matrisi 12 sayı içermelidir.");
            return new Matrix(parts.Select(ParseNumber).ToArray());
        }
        static string[] Words(string text) { return (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries); }
        static double Number(XElement element, string name) { return ParseNumber((string)element.Attribute(name)); }
        static double ParseNumber(string text)
        {
            double value;
            if (!Double.TryParse(text, NumberStyles.Float, Inv, out value) || Double.IsNaN(value) || Double.IsInfinity(value)) throw Bad("Geçersiz sayısal model verisi.");
            return value;
        }
        static int Integer(XElement element, string name)
        {
            int value;
            if (!Int32.TryParse((string)element.Attribute(name), NumberStyles.Integer, Inv, out value)) throw Bad("Geçersiz veya eksik " + name + " değeri.");
            return value;
        }
        static Point FloatPoint(Point p)
        {
            float x=(float)p.X, y=(float)p.Y, z=(float)p.Z;
            if (Single.IsNaN(x) || Single.IsInfinity(x) || Single.IsNaN(y) || Single.IsInfinity(y) || Single.IsNaN(z) || Single.IsInfinity(z)) throw Bad("Koordinatlar STL sayı aralığı dışında.");
            return new Point(x,y,z);
        }
        static string Format(Point p) { return ((float)p.X).ToString("R",Inv)+" "+((float)p.Y).ToString("R",Inv)+" "+((float)p.Z).ToString("R",Inv); }
        static void WritePoint(BinaryWriter writer, Point p) { writer.Write((float)p.X); writer.Write((float)p.Y); writer.Write((float)p.Z); }
        static void Report(IProgress<string> progress, string message) { if (progress != null) progress.Report(message); }
        static Exception Bad(string message) { return new InvalidDataException(message); }

        static string PartPath(string path, string current)
        {
            if (String.IsNullOrWhiteSpace(path) || path.Contains("\\") || path.Contains(":")) throw Bad("Geçersiz paket yolu.");
            path = Uri.UnescapeDataString(path);
            if (path.Contains("\\") || path.Contains(":") || path.Contains("?") || path.Contains("#") || path.Contains("\0")) throw Bad("Geçersiz paket yolu.");
            string basePath = path.StartsWith("/", StringComparison.Ordinal) ? "" : (current.Contains("/") ? current.Substring(0, current.LastIndexOf('/')+1) : "");
            var parts = new List<string>();
            foreach (string part in (basePath+path).Split('/'))
            {
                if (part == "" || part == ".") continue;
                if (part == "..") { if (parts.Count == 0) throw Bad("Paket dışına çıkan model yolu."); parts.RemoveAt(parts.Count-1); }
                else parts.Add(part);
            }
            if (parts.Count == 0) throw Bad("Boş paket yolu.");
            return String.Join("/", parts);
        }
    }
}
