param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = [ordered]@{
    UI_BarFrame_Player = @(512, 64)
    UI_BarFrame_Boss = @(1024, 64)
    UI_Icon_Part_Arm = @(128, 128)
    UI_Icon_Part_Arm_Broken = @(128, 128)
    UI_Icon_Part_Core = @(128, 128)
    UI_Icon_Part_Core_Broken = @(128, 128)
    UI_LockOn_01 = @(128, 128)
}
Add-Type -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives -TypeDefinition @'
using System;
using System.Drawing;
public static class UIExportCheck {
    public static Rectangle Bounds(Bitmap image) {
        int left=image.Width, top=image.Height, right=-1, bottom=-1;
        for(int y=0;y<image.Height;y++) for(int x=0;x<image.Width;x++) {
            if(image.GetPixel(x,y).A <= 32) continue;
            left=Math.Min(left,x); top=Math.Min(top,y);
            right=Math.Max(right,x); bottom=Math.Max(bottom,y);
        }
        if(right<0) throw new Exception("Empty source image");
        return Rectangle.FromLTRB(left,top,right+1,bottom+1);
    }
    public static void Grayscale(Bitmap image) {
        for(int y=0;y<image.Height;y++) for(int x=0;x<image.Width;x++) {
            var c=image.GetPixel(x,y);
            int gray=(int)Math.Round(0.2126*c.R+0.7152*c.G+0.0722*c.B);
            image.SetPixel(x,y,Color.FromArgb(c.A<=8 ? 0 : c.A,gray,gray,gray));
        }
    }
    public static void Check(Bitmap image,int width,int height,bool hollow) {
        if(image.Width!=width || image.Height!=height) throw new Exception("Wrong dimensions");
        bool clear=false,solid=false;
        for(int y=0;y<height;y++) for(int x=0;x<width;x++) {
            var c=image.GetPixel(x,y);
            if(c.R!=c.G || c.G!=c.B) throw new Exception("Non-neutral RGB");
            clear |= c.A==0; solid |= c.A>200;
        }
        if(!clear || !solid) throw new Exception("Missing useful alpha");
        int checkX=width==1024 ? width/4 : width/2;
        int checkY=width==1024 ? height*2/3 : height/2;
        if(hollow && image.GetPixel(checkX,checkY).A!=0) throw new Exception("Fill area must remain empty");
    }
}
'@
foreach ($name in $sizes.Keys) {
    $width,$height = $sizes[$name]
    $target = Join-Path $PSScriptRoot "$name.png"
    if (!$CheckOnly) {
        $source = [System.Drawing.Bitmap]::new((Join-Path $PSScriptRoot "Sources~/${name}_Source.png"))
        $rect = [System.Drawing.Rectangle]::new(0,0,$source.Width,$source.Height)
        if ($name.StartsWith('UI_BarFrame')) { $rect = [UIExportCheck]::Bounds($source) }
        $output = [System.Drawing.Bitmap]::new($width,$height,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [System.Drawing.Graphics]::FromImage($output)
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $graphics.DrawImage($source,[System.Drawing.Rectangle]::new(0,0,$width,$height),$rect,[System.Drawing.GraphicsUnit]::Pixel)
        $graphics.Dispose()
        [UIExportCheck]::Grayscale($output)
        $output.Save($target,[System.Drawing.Imaging.ImageFormat]::Png)
        $source.Dispose(); $output.Dispose()
        Write-Output "$name source crop $rect"
    }
    $check = [System.Drawing.Bitmap]::new($target)
    [UIExportCheck]::Check($check,$width,$height,($name.StartsWith('UI_BarFrame') -or $name -eq 'UI_LockOn_01'))
    $check.Dispose()
    Write-Output "$name PASS ${width}x${height} grayscale + alpha"
}
