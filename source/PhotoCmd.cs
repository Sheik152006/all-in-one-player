// The PowerShell module: Edit-Photo, Get-PhotoInfo and Get-PhotoEditStep. Originals are never written to.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Photo editing for PowerShell, part of All-in-One Player")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace AioPlayer
{
    public abstract class PhotoCmdlet : PSCmdlet
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string p); static bool tried;
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)][Alias("FullName")] public string[] Path;
        // libmpv opens the few photo formats that Windows cannot.
        protected override void BeginProcessing()
        {
            if (tried) return; tried = true; foreach (var d in new[] { System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "All-in-One Player") }) { var f = System.IO.Path.Combine(d, "libmpv-2.dll"); if (File.Exists(f) && LoadLibrary(f) != IntPtr.Zero) return; }
        }
        protected IEnumerable<string> Files()
        {
            foreach (var p in Path)
            {
                var l = new List<string>(); try { ProviderInfo pr; if (File.Exists(GetUnresolvedProviderPathFromPSPath(p))) l.Add(GetUnresolvedProviderPathFromPSPath(p)); else l.AddRange(GetResolvedProviderPathFromPSPath(p, out pr).Where(File.Exists)); if (l.Count == 0) throw new FileNotFoundException("No photo was found at " + p); }
                catch (Exception ex) { WriteError(new ErrorRecord(ex, "PhotoNotFound", ErrorCategory.ObjectNotFound, p)); } foreach (var f in l) yield return f;
            }
        }
    }

    [Cmdlet("Edit", "Photo")]
    [OutputType(typeof(FileInfo))]
    public class EditPhoto : PhotoCmdlet
    {
        [Parameter(Position = 1)] public string[] Step; [Parameter] public string Output; [Parameter][ValidateSet("jpg", "png", "tif", "bmp", "gif", "pdf", "psd", "aioedit")] public string Format; [Parameter][ValidateRange(1, 100)] public int Quality = 92; [Parameter] public int Longest; [Parameter] public SwitchParameter Replace; [Parameter] public SwitchParameter NoDetails;
        [Parameter] public SwitchParameter Auto; [Parameter] public string Look, Lut; [Parameter] [ValidateRange(0, 100)] public double LutStrength = 100; [Parameter] public string Crop, Resize, Text, Flip; [Parameter] public double? Straighten, Rotate, Exposure, Contrast, Highlights, Shadows, Whites, Blacks, Temperature, Tint, Vibrance, Saturation, Clarity, Dehaze, Sharpen, Denoise, Vignette, Grain; [Parameter] public SwitchParameter BlackAndWhite;
        readonly List<string> steps = new List<string>(); int done; readonly HashSet<string> made = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static string N(double v) { return v.ToString(CultureInfo.InvariantCulture); }
        protected override void BeginProcessing()
        {
            base.BeginProcessing(); if (Rotate.HasValue) steps.Add("rotate " + N(Rotate.Value)); if (Flip != null) steps.Add("flip " + Flip); if (Straighten.HasValue) steps.Add("straighten " + N(Straighten.Value)); if (Crop != null) steps.Add("crop " + Crop.Replace(",", " ")); if (Auto) steps.Add("auto"); if (Look != null) steps.Add("look " + Look); if (Lut != null) { var lp = Lut; if (lp.EndsWith(".cube", StringComparison.OrdinalIgnoreCase) && AioPlayer.Lut.Find(lp) == null) lp = GetUnresolvedProviderPathFromPSPath(lp); steps.Add("lut \"" + lp + "\" strength=" + N(LutStrength)); }
            var set = new List<string>(); Action<string, double?> add = (k, v) => { if (v.HasValue) set.Add(k + "=" + N(v.Value)); };
            add("exposure", Exposure); add("contrast", Contrast); add("highlights", Highlights); add("shadows", Shadows); add("whites", Whites); add("blacks", Blacks); add("temp", Temperature); add("tint", Tint); add("vibrance", Vibrance); add("saturation", Saturation); add("clarity", Clarity); add("dehaze", Dehaze); add("sharpen", Sharpen); add("denoise", Denoise); add("vignette", Vignette); add("grain", Grain); if (BlackAndWhite) set.Add("bw=1");
            if (set.Count > 0) steps.Add("set " + string.Join(" ", set)); if (Step != null) steps.AddRange(Step.SelectMany(s => s.Split('\n')).Select(s => s.Trim()).Where(s => s != "")); if (Text != null) steps.Add("text \"" + Text.Replace("\"", "\u201D") + "\" y=92% shadow=1"); if (Resize != null) steps.Add("resize " + Resize);
        }
        protected override void ProcessRecord()
        {
            foreach (var f in Files())
                try
                {
                    var w = Stopwatch.StartNew(); WriteProgress(new ProgressRecord(1, "Editing photos", System.IO.Path.GetFileName(f)) { StatusDescription = System.IO.Path.GetFileName(f) + " (" + (done + 1) + ")" }); var d = Doc.Open(f); d.Limit = 0; foreach (var s in steps) { WriteVerbose(s); EditSteps.Run(d, s); }
                    var to = Target(d, f); d.Save(to, Quality, !NoDetails, Longest); made.Add(to); done++; var o = new PSObject(new FileInfo(to)); o.Properties.Add(new PSNoteProperty("Original", f)); o.Properties.Add(new PSNoteProperty("Width", d.S.W)); o.Properties.Add(new PSNoteProperty("Height", d.S.H)); o.Properties.Add(new PSNoteProperty("Seconds", Math.Round(w.Elapsed.TotalSeconds, 1))); WriteObject(o); Pool.Clear(); d = null; GC.Collect();
                }
                catch (PipelineStoppedException) { throw; }
                catch (Exception ex) { WriteError(new ErrorRecord(new Exception(System.IO.Path.GetFileName(f) + ": " + ex.Message, ex), "PhotoNotEdited", ErrorCategory.InvalidOperation, f)); }
        }
        string Target(Doc d, string f)
        {
            var e = System.IO.Path.GetExtension(f).ToLowerInvariant(); var ext = Format != null ? "." + Format : Doc.SaveTypes.Contains(e) ? e : ".jpg"; if (Output == null) return d.FreeName(ext); var o = GetUnresolvedProviderPathFromPSPath(Output);
            bool folder = Output.EndsWith("\\") || Output.EndsWith("/") || Directory.Exists(o) || System.IO.Path.GetExtension(o) == ""; if (folder) { Directory.CreateDirectory(o); o = System.IO.Path.Combine(o, System.IO.Path.GetFileNameWithoutExtension(f) + ext); } else { if (made.Contains(o)) throw new InvalidOperationException("Give a folder as -Output when editing more than one photo"); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(o)); }
            if (string.Equals(o, System.IO.Path.GetFullPath(f), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("That would replace the original photo. Choose another name or folder"); if (made.Contains(o) || File.Exists(o) && !Replace) { if (!folder) throw new InvalidOperationException(o + " already exists. Add -Replace to write over it"); var b = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(o), System.IO.Path.GetFileNameWithoutExtension(o)); int i = 2; while (File.Exists(b + " " + i + ext)) i++; o = b + " " + i + ext; }
            return o;
        }
    }

    [Cmdlet("Get", "PhotoInfo")]
    public class GetPhotoInfo : PhotoCmdlet
    {
        protected override void ProcessRecord() { foreach (var f in Files()) try { var p = Photos.Load(f); var o = new PSObject(); Action<string, object> a = (k, v) => o.Properties.Add(new PSNoteProperty(k, v)); a("Name", System.IO.Path.GetFileName(f)); a("Width", p.Image.PixelWidth); a("Height", p.Image.PixelHeight); a("SizeMB", Math.Round(new FileInfo(f).Length / 1048576.0, 2)); foreach (var x in p.Info) if (o.Properties[x.Key] == null) a(x.Key.Replace(" ", ""), x.Value); a("FullName", f); WriteObject(o); } catch (Exception ex) { WriteError(new ErrorRecord(ex, "PhotoNotRead", ErrorCategory.ReadError, f)); } }
    }

    [Cmdlet("Get", "PhotoLut")]
    public class GetPhotoLut : PSCmdlet
    {
        [Parameter(Position = 0)] public string Name = "*"; [Parameter] public string Group = "*";
        protected override void ProcessRecord() { var m = new WildcardPattern(Name, WildcardOptions.IgnoreCase); var g = new WildcardPattern(Group, WildcardOptions.IgnoreCase); foreach (var l in Lut.All) if (m.IsMatch(l.Name) && g.IsMatch(l.Group)) { var o = new PSObject(); o.Properties.Add(new PSNoteProperty("Name", l.Name)); o.Properties.Add(new PSNoteProperty("Group", l.Group)); WriteObject(o); } }
    }

    [Cmdlet("Get", "PhotoEditStep")]
    public class GetPhotoEditStep : PSCmdlet
    {
        [Parameter(Position = 0)] public string Name = "*";
        protected override void ProcessRecord() { var m = new WildcardPattern(Name, WildcardOptions.IgnoreCase); foreach (var h in EditSteps.Help) if (m.IsMatch(h[0])) { var o = new PSObject(); o.Properties.Add(new PSNoteProperty("Step", h[0])); o.Properties.Add(new PSNoteProperty("Example", h[1])); o.Properties.Add(new PSNoteProperty("What", h[2])); WriteObject(o); } }
    }
}
