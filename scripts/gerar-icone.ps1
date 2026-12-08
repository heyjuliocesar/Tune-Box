# Desenha o logo do TuneBox (o coracao de "vida extra") e grava o arquivo de icone do app, com
# quatro tamanhos dentro: 16, 32, 48 e 256 pixels. O desenho e o mesmo da previa
# docs\design\previa-fundos.html, feito por nos: nada vem de outro programa.
# So precisa rodar de novo se o desenho mudar; o .ico gerado fica guardado no repositorio.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\gerar-icone.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$destino = Join-Path $PSScriptRoot '..\src\TuneBox.App\Assets\TuneBox.ico'
New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null

# Desenha o logo num quadrado de $lado pixels e devolve a imagem como PNG (um vetor de bytes).
# As medidas abaixo estao numa regua de 64 unidades, a mesma do SVG da previa; ScaleTransform
# amplia ou reduz tudo para o tamanho pedido.
function Desenhar([int]$lado) {
    $bmp = New-Object Drawing.Bitmap $lado, $lado
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'      # bordas suaves
    $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($lado / 64, $lado / 64)

    # Fundo: quadrado azul-escuro com cantos bem arredondados (raio 22 de 64).
    $fundo = New-Object Drawing.Drawing2D.GraphicsPath
    $d = 44 # diametro do arco de cada canto
    $fundo.AddArc(0, 0, $d, $d, 180, 90); $fundo.AddArc(64 - $d, 0, $d, $d, 270, 90)
    $fundo.AddArc(64 - $d, 64 - $d, $d, $d, 0, 90); $fundo.AddArc(0, 64 - $d, $d, $d, 90, 90)
    $fundo.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0x17, 0x1A, 0x33))), $fundo)

    # Coracao: seis curvas, na mesma ordem do caminho do SVG. Cada linha e uma curva de Bezier:
    # ponto de partida, dois pontos de controle e ponto de chegada.
    $c = New-Object Drawing.Drawing2D.GraphicsPath
    $c.AddBezier(32, 50, 18, 41, 12, 34, 12, 26)
    $c.AddBezier(12, 26, 12, 20, 16.6, 15.5, 22.3, 15.5)
    $c.AddBezier(22.3, 15.5, 26.3, 15.5, 30, 17.7, 32, 21.3)
    $c.AddBezier(32, 21.3, 34, 17.7, 37.7, 15.5, 41.7, 15.5)
    $c.AddBezier(41.7, 15.5, 47.4, 15.5, 52, 20, 52, 26)
    $c.AddBezier(52, 26, 52, 34, 46, 41, 32, 50)
    $c.CloseFigure()
    $rosa = New-Object Drawing.Drawing2D.LinearGradientBrush (
        (New-Object Drawing.PointF 12, 15), (New-Object Drawing.PointF 52, 50),
        [Drawing.Color]::FromArgb(0xFF, 0x8A, 0xA6), [Drawing.Color]::FromArgb(0xE0, 0x35, 0x6F))
    $g.FillPath($rosa, $c)

    # Brilho: uma elipse branca meio transparente, inclinada, no alto a esquerda do coracao.
    # Em 16 pixels ela viraria um borrao, entao so entra nos tamanhos maiores.
    if ($lado -ge 32) {
        $g.TranslateTransform(21.5, 23.5); $g.RotateTransform(-35)
        $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(191, 255, 255, 255))), -4.5, -3, 9, 6)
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
