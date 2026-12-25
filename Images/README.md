# Images

Logo of NETworkManager. `NETworkManager.svg` is the source, the `.png` files and `NETworkManager.ico` are created from it.

## Create the images from the SVG

Only needed if `NETworkManager.svg` changes. Requires [ImageMagick 7](https://imagemagick.org/script/download.php#windows)
(the portable version is enough, adjust `$Magick` if it isn't in the `PATH`). Run it in this folder:

```powershell
$Magick = "magick"

# PNG files
foreach ($Size in 16, 24, 32, 48, 64, 96, 128, 256, 512) {
    & $Magick -density 1200 -background transparent NETworkManager.svg -resize "$($Size)x$($Size)" "NETworkManager_$($Size)x$($Size).png"
}

# Icon (maximum size 256)
& $Magick -density 1200 -background transparent NETworkManager.svg -define icon:auto-resize=256,192,128,96,64,48,40,32,24,16 NETworkManager.ico
```

Then copy the icon and the logo to the application and the website:

```powershell
Copy-Item NETworkManager.ico ..\Source\NETworkManager\NETworkManager.ico
Copy-Item NETworkManager.ico ..\Website\static\img\favicon.ico
Copy-Item NETworkManager.svg ..\Website\static\img\logo.svg
```
