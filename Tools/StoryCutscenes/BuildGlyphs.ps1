param([string]$ProjectRoot = (Split-Path (Split-Path $PSScriptRoot)), [string]$PreviewPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies 'System.Drawing.Common','System.Drawing.Primitives','System.Private.Windows.GdiPlus','System.Private.Windows.Core','System.Collections' -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Text;
public sealed class StoryGlyphRaster : IDisposable {
 PrivateFontCollection collection=new PrivateFontCollection();
 Font font;
 StringFormat format;
 public StoryGlyphRaster(string path) {
  collection.AddFontFile(path);
  font=new Font(collection.Families[0],10,FontStyle.Regular,GraphicsUnit.Pixel);
  format=(StringFormat)StringFormat.GenericTypographic.Clone();
  format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap;
 }
 public string Raster(char ch) {
  using(var b=new Bitmap(24,24))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.Black);g.TextRenderingHint=TextRenderingHint.SingleBitPerPixelGridFit;
   g.DrawString(ch.ToString(),font,Brushes.White,0,0,format);
   int advance=(int)Math.Round(g.MeasureString(ch.ToString(),font,100,format).Width);
   advance=Math.Max(1,advance);
   int last=-1,minY=24,maxY=-1;
   for(int y=0;y<24;y++)for(int x=0;x<24;x++)if(b.GetPixel(x,y).R>127){last=Math.Max(last,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);}
   if(last>=advance)advance=last+1;
   if(maxY>=12)throw new Exception("Glyph exceeds 12px baseline: "+ch+" y="+minY+".."+maxY);
   string bits="";
   for(int y=0;y<12;y++)for(int x=0;x<advance;x++)bits+=b.GetPixel(x,y).R>127?"1":"0";
   if(ch!=' '&&last<0)throw new Exception("Empty glyph: "+ch);
   return advance+","+bits;
  }
 }
 public void Dispose(){format.Dispose();font.Dispose();collection.Dispose();}
}
'@
$cataloguePath=Join-Path $ProjectRoot 'Assets\_Project\Resources\StoryCutscenes\Catalogue.json'
$fontPath=Join-Path $ProjectRoot 'Assets\_Project\Art\UI\Fonts\Galmuri9.ttf'
$catalogue=Get-Content -Raw -LiteralPath $cataloguePath | ConvertFrom-Json
$oldGlyphs=@{};foreach($glyph in $catalogue.glyphs){$oldGlyphs[$glyph.character]=$glyph}
$characters=[Collections.Generic.SortedSet[char]]::new()
foreach($glyph in $catalogue.glyphs){[void]$characters.Add($glyph.character[0])}
foreach($cut in $catalogue.cuts){foreach($value in @($cut.label)+@($cut.lines|ForEach-Object{$_.speaker;$_.text})){foreach($ch in $value.ToCharArray()){[void]$characters.Add($ch)}}}
$raster=[StoryGlyphRaster]::new($fontPath)
try{
 $glyphs=@(foreach($ch in $characters){
  $parts=$raster.Raster($ch).Split(',',2);$width=[int]$parts[0]
  [pscustomobject]@{character=[string]$ch;w=$width;h=12;advance=$width;bits=$parts[1]}
 })
}finally{$raster.Dispose()}
$catalogue.glyphs=$glyphs
$catalogue | Add-Member -NotePropertyName fontSource -NotePropertyValue 'Galmuri9.ttf / 10px / single-bit raster' -Force
[IO.File]::WriteAllText($cataloguePath,($catalogue|ConvertTo-Json -Depth 8 -Compress),[Text.UTF8Encoding]::new($false))
if($PreviewPath){
 $sample='법떠와철쇄딘망괜찮죽몸영혼돌아뺏빼앗그랬어스킵'
 $image=[Drawing.Bitmap]::new(720,360);$graphics=[Drawing.Graphics]::FromImage($image);$graphics.Clear([Drawing.Color]::FromArgb(7,11,24))
 $labelFont=[Drawing.Font]::new('Consolas',12)
 $graphics.DrawString('Before / Galmuri9 (same 10px grid)', $labelFont,[Drawing.Brushes]::White,4,4)
 $newGlyphs=@{};foreach($glyph in $glyphs){$newGlyphs[$glyph.character]=$glyph}
 for($j=0;$j -lt $sample.Length;$j++){
  $key=[string]$sample[$j];$x=($j%12)*60;$y=[int][Math]::Floor($j/12)*140+30
  for($variant=0;$variant -lt 2;$variant++){
   $glyph=if($variant -eq 0){$oldGlyphs[$key]}else{$newGlyphs[$key]}
   if($null -eq $glyph){continue}
   for($gy=0;$gy -lt $glyph.h;$gy++){for($gx=0;$gx -lt $glyph.w;$gx++){if($glyph.bits[$gy*$glyph.w+$gx] -eq '1'){$graphics.FillRectangle([Drawing.Brushes]::White,($x+$gx*4),($y+$variant*56+$gy*4),4,4)}}}
  }
 }
 $image.Save($PreviewPath);$graphics.Dispose();$image.Dispose();$labelFont.Dispose()
}
Write-Output "Rebuilt $($glyphs.Count) glyphs from existing Galmuri9 at native 10px."
