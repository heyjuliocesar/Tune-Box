# Desenha o logo do TuneBox (a "fileira do inicio": tres blocos, o do meio maior, roxo e com um
# play) e grava o arquivo de icone do app, com quatro tamanhos dentro: 16, 32, 48 e 256 pixels.
# O desenho e o mesmo do cabecalho (MainWindow.xaml), feito por nos: nada vem de outro programa.
# So precisa rodar de novo se o desenho mudar; o .ico gerado fica guardado no repositorio.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\gerar-icone.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$destino = Join-Path $PSScriptRoot '..\src\TuneBox.App\Assets\TuneBox.ico'
New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null

function Cor([string]$hex) { [Drawing.ColorTranslator]::FromHtml($hex) }

# Pinta um retangulo de cantos redondos. Com duas cores, faz um degrade de $cor1 ate $cor2.
function Bloco($g, [float]$x, [float]$y, [float]$w, [float]$h, [float]$raio, [string]$cor1, [string]$cor2 = $cor1, [float]$angulo = 90) {
    $f = New-Object Drawing.Drawing2D.GraphicsPath
    $d = $raio * 2 # diametro do arco de cada canto
    $f.AddArc($x, $y, $d, $d, 180, 90); $f.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $f.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $f.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $f.CloseFigure()
    $pincel = New-Object Drawing.Drawing2D.LinearGradientBrush ((New-Object Drawing.RectangleF $x, $y, $w, $h), (Cor $cor1), (Cor $cor2), $angulo)
    $g.FillPath($pincel, $f)
}

# Desenha o logo num quadrado de $lado pixels e devolve a imagem como PNG (um vetor de bytes).
# As medidas estao numa regua de 64 unidades; ScaleTransform amplia ou reduz tudo para o tamanho
# pedido. Em 16 pixels o desenho e outro, mais simples, com cada medida num pixel inteiro: reduzido,
# o de 64 viraria um borrao.
function Desenhar([int]$lado) {
    $bmp = New-Object Drawing.Bitmap $lado, $lado
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'      # bordas suaves
    $g.PixelOffsetMode = 'HighQuality'

    if ($lado -lt 32) {
        Bloco $g 0 0 16 16 4 '#171A33'
        $g.FillRectangle((New-Object Drawing.SolidBrush (Cor '#7F87B8')), 0, 5, 2, 6)
        $g.FillRectangle((New-Object Drawing.SolidBrush (Cor '#7F87B8')), 14, 5, 2, 6)
        Bloco $g 3 3 10 10 3 '#8450F2'
        $play = 6.5, 5.2, 6.5, 10.8, 11, 8
    }
    else {
        $g.ScaleTransform($lado / 64, $lado / 64)
        Bloco $g 0 0 64 64 17 '#171A33'
        Bloco $g 3 21 9.5 22 4 '#7F87B8' '#555D8F'
        Bloco $g 51.5 21 9.5 22 4 '#7F87B8' '#555D8F'
        Bloco $g 15 15 34 34 10.5 '#A880FF' '#6B33E6' 45
        $play = 27.4, 25, 27.4, 39, 39.6, 32
    }
    $pontos = [Drawing.PointF[]]@((New-Object Drawing.PointF $play[0], $play[1]), (New-Object Drawing.PointF $play[2], $play[3]), (New-Object Drawing.PointF $play[4], $play[5]))
    $g.FillPolygon([Drawing.Brushes]::White, $pontos)
    if ($lado -ge 32) {
        # O contorno de canto redondo tira as pontas do triangulo.
        $caneta = New-Object Drawing.Pen ([Drawing.Color]::White), 3
        $caneta.LineJoin = 'Round'
        $g.DrawPolygon($caneta, $pontos)
    }
    $g.Dispose()

    $ms = New-Object IO.MemoryStream
    if ($lado -ge 256) {
        # O tamanho grande vai como um PNG inteiro (aceito desde o Windows Vista; ocupa menos).
        $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    }
    else {
        # Os pequenos vao no formato classico, que todo programa sabe ler: um cabecalho
        # BITMAPINFOHEADER (40 bytes), os pixels de baixo para cima em azul-verde-vermelho-alfa,
        # e uma "mascara" de 1 bit por pixel (toda zerada: quem manda e o alfa).
        $w = New-Object IO.BinaryWriter $ms
        $w.Write([uint32]40); $w.Write([int32]$lado); $w.Write([int32]($lado * 2)) # altura dobrada: pixels + mascara
        $w.Write([uint16]1); $w.Write([uint16]32)                                  # planos; bits por pixel
        $w.Write((New-Object byte[] 24))                                           # campos que ficam em zero
        for ($y = $lado - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $lado; $x++) {
                $p = $bmp.GetPixel($x, $y)
                $w.Write([byte]$p.B); $w.Write([byte]$p.G); $w.Write([byte]$p.R); $w.Write([byte]$p.A)
            }
        }
        # Cada linha da mascara ocupa um multiplo de 4 bytes.
        $w.Write((New-Object byte[] ([int]([math]::Ceiling($lado / 32) * 4) * $lado)))
    }
    $bmp.Dispose()
    , $ms.ToArray() # a virgula impede o PowerShell de desmontar o vetor
}

# Um .ico e: cabecalho (6 bytes), uma ficha de 16 bytes por tamanho e, depois, as imagens.
$tamanhos = 16, 32, 48, 256
$imagens = $tamanhos | ForEach-Object { , (Desenhar $_) }
$ms = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $ms
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$tamanhos.Count) # reservado, tipo 1 = icone, quantas imagens
$posicao = 6 + 16 * $tamanhos.Count
for ($i = 0; $i -lt $tamanhos.Count; $i++) {
    $lado = $tamanhos[$i] % 256                      # 256 nao cabe em 1 byte: grava-se 0
    $w.Write([byte]$lado); $w.Write([byte]$lado)     # largura e altura
    $w.Write([byte]0); $w.Write([byte]0)             # sem paleta de cores; reservado
    $w.Write([uint16]1); $w.Write([uint16]32)        # planos; bits por pixel
    $w.Write([uint32]$imagens[$i].Length)            # tamanho da imagem em bytes
    $w.Write([uint32]$posicao)                       # onde ela comeca dentro do arquivo
    $posicao += $imagens[$i].Length
}
foreach ($imagem in $imagens) { $w.Write($imagem) }
[IO.File]::WriteAllBytes($destino, $ms.ToArray())
"Gravado: $((Resolve-Path $destino).Path) ($($ms.Length) bytes, tamanhos: $($tamanhos -join ', '))"
