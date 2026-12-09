# Copies the Microsoft Rocketbox avatars and clips (MIT) from a download folder into the Unity project.
# FBX files are copied as they are; 2048² TGA textures become 1024² JPG (colour, normal) and a 512² PNG
# for the opacity map (lashes, hair cards). Specular maps are not used (URP Lit takes smoothness instead).
# Usage: ./import-rocketbox.ps1 [-Source C:\SokakOkey\downloads\rocketbox]
param([string]$Source = 'C:\SokakOkey\downloads\rocketbox')
$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot 'Assets\Art\Characters'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Drawing.Imaging; using System.IO;
public static class Tga {
  // uncompressed 24/32-bit truecolour TGA (type 2), the only kind Rocketbox ships
  public static Bitmap Read(string path) {
    var b = File.ReadAllBytes(path);
    int idLen = b[0], type = b[2], w = b[12] | b[13] << 8, h = b[14] | b[15] << 8, bpp = b[16], desc = b[17];
    if (type != 2 || (bpp != 24 && bpp != 32)) throw new Exception(path + ": unsupported TGA type " + type + "/" + bpp);
    int px = bpp / 8, off = 18 + idLen + (b[1] == 1 ? (b[5] | b[6] << 8) * ((b[7] + 7) / 8) : 0);
    bool top = (desc & 0x20) != 0;
    var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
    var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
    var row = new byte[w * 4];
    for (int y = 0; y < h; y++) {
      int src = off + (top ? y : h - 1 - y) * w * px;
      for (int x = 0; x < w; x++) {
        row[x * 4] = b[src + x * px]; row[x * 4 + 1] = b[src + x * px + 1]; row[x * 4 + 2] = b[src + x * px + 2];
        row[x * 4 + 3] = px == 4 ? b[src + x * px + 3] : (byte)255;
      }
      System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
    }
    bmp.UnlockBits(data);
    return bmp;
  }
  public static void Save(string src, string dst, int size, bool png) {
    using (var big = Read(src))
    using (var small = new Bitmap(size, size, PixelFormat.Format32bppArgb))
    using (var g = Graphics.FromImage(small)) {
      g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
      g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
      g.DrawImage(big, new Rectangle(0, 0, size, size));
      if (png) { small.Save(dst, ImageFormat.Png); return; }
      var enc = Array.Find(ImageCodecInfo.GetImageEncoders(), e => e.MimeType == "image/jpeg");
      var ps = new EncoderParameters(1); ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
      small.Save(dst, enc, ps);
    }
  }
}
'@
$ids = @{ Male_Adult_01 = 'm01'; Male_Adult_02 = 'm02'; Male_Adult_03 = 'm03'; Male_Adult_05 = 'm05'; Male_Adult_08 = 'm08'; Male_Adult_14 = 'm14'; Female_Adult_01 = 'f01'; Female_Adult_04 = 'f04'; Female_Adult_09 = 'f09' }
foreach ($name in $ids.Keys) {
  $id = $ids[$name]
  $out = Join-Path $dest $id
  New-Item -ItemType Directory -Force $out | Out-Null
  Copy-Item (Join-Path $Source "$name\$name.fbx") (Join-Path $out "$id.fbx") -Force
  Get-ChildItem (Join-Path $Source "$name\Textures") -Filter *.tga | Where-Object { $_.Name -match '^[mf][0-9]{3}_((body|head)_(color|normal)|opacity_color).tga$' } | ForEach-Object {
    $opacity = $_.Name -match '_opacity'
    $dst = Join-Path $out ($_.BaseName + $(if ($opacity) { '.png' } else { '.jpg' }))
    if (-not (Test-Path $dst)) { [Tga]::Save($_.FullName, $dst, $(if ($opacity) { 512 } else { 1024 }), $opacity) }
  }
  "imported $id"
}
$anims = Join-Path $dest 'Anims'
New-Item -ItemType Directory -Force $anims | Out-Null
$clips = 'm_idle_neutral_01', 'm_walk_neutral_01', 'm_run_neutral_01', 'm_sit_chair_idle_neutral_01', 'm_wave_01', 'm_gestic_laugh_loud', 'm_dancing_neutral', 'm_cheer_01'
foreach ($c in $clips) { Copy-Item (Join-Path $Source "anims\$c.fbx") (Join-Path $anims "$c.fbx") -Force }
"clips: $((Get-ChildItem $anims -Filter *.fbx).Count)"
