# PSO Otimização

Inicializador independente para personalizar uma instalação local de Pro Soccer Online pela Steam. Inclui seleção de cores, importação de imagens, perfis e restauração.

## Cor do campo

No Windows, abra **Personalizar → Cor do campo → Escolher cor**. No CachyOS, use **I → Cor do campo** e digite uma cor RGB como `#000000`. As marcações brancas usam um material separado. O tom em cena também depende da iluminação e do processamento de imagem.

## Compilação

Os scripts em `work/` montam o inicializador Windows (.NET Framework) e o pacote CachyOS. O editor usa Python, Pillow e Retoc. O executável Windows incorpora o editor empacotado com PyInstaller.

A compilação completa usa dados da versão compatível do jogo instalada localmente. Os scripts de preparação recebem as exportações em pastas como `work/pso-all`, `work/pso-cooked`, `work/sky-source`, `work/custom-source` e `work/custom-audio`. Consulte os caminhos declarados em cada script. Os principais comandos, na ordem, são:

1. Prepare os pacotes de desempenho e texturas a partir dos arquivos locais.
2. Execute `python work/build_custom_assets.py`, `python work/build_editor_assets.py` e `python work/build_sky_material.py`.
3. Execute `python -m PyInstaller --distpath work/editor-dist work/EditorImagem.spec`.
4. Execute `pwsh -File work/build-pso-launcher.ps1` e `powershell -File work/build-pso-cachyos.ps1`.

O GitHub contém o código. O executável, os arquivos do jogo e as chaves geradas são locais.

## Imagem do céu

Em **Personalizar → Céu personalizado → Trocar e aplicar imagem**, selecione uma imagem PNG, JPEG, BMP ou WebP. O editor gera o pacote com os pixels importados, seleciona o perfil de imagem no lugar dos estilos de céu antigos, salva a seleção e aplica com o jogo fechado. No CachyOS, use **I** para importar e **J** para aplicar.

O conversor está em `work/editor/image_editor.py`. A preparação do material está em `work/build_sky_material.py`. Os arquivos do jogo e as imagens importadas são gerados localmente.
