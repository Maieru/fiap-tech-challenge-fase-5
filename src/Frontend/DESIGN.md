---
name: FIAP X
description: Interface de envio de vídeos e extração de quadros.
colors:
  accent: "#dc114e"
  hover: "#ba093f"
  pressed: "#980733"
  pink: "#fff0f5"
  ink: "#191924"
  muted: "#656577"
  white: "#fff"
  paper: "#f7f7fa"
  soft: "#f0f0f5"
  line: "#dedee7"
typography:
  display:
    fontFamily: "'Manrope Variable', sans-serif"
    fontSize: "3.25rem"
    fontWeight: 800
    lineHeight: 1.09
    letterSpacing: "-.04em"
  headline:
    fontFamily: "'Manrope Variable', sans-serif"
    fontSize: "2.125rem"
    fontWeight: 800
    lineHeight: 1.2
    letterSpacing: "-.035em"
  title:
    fontFamily: "'Manrope Variable', sans-serif"
    fontSize: "1.375rem"
    fontWeight: 800
    lineHeight: 1.2
    letterSpacing: "-.035em"
  action:
    fontFamily: "'Manrope Variable', sans-serif"
    fontSize: ".9375rem"
    fontWeight: 750
  timecode:
    fontFamily: "Consolas, monospace"
    fontSize: ".75rem"
    fontWeight: 500
    lineHeight: 1.2
    letterSpacing: ".025em"
rounded:
  control: "10px"
  list: "15px"
  dropzone: "18px"
  status: "20px"
  poster: "22px"
spacing:
  action: "9px"
  group: "12px"
  section: "24px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.white}"
    typography: "{typography.action}"
    rounded: "{rounded.control}"
    padding: "0 22px"
  button-primary-hover:
    backgroundColor: "{colors.hover}"
  button-primary-active:
    backgroundColor: "{colors.pressed}"
  button-secondary:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink}"
    typography: "{typography.action}"
    rounded: "{rounded.control}"
    padding: "0 22px"
  button-secondary-hover:
    backgroundColor: "{colors.soft}"
  field:
    backgroundColor: "{colors.white}"
    rounded: "{rounded.control}"
  navigation:
    textColor: "{colors.muted}"
  navigation-active:
    textColor: "{colors.accent}"
  status:
    rounded: "{rounded.status}"
    padding: "6px 10px"
  viewfinder:
    typography: "{typography.timecode}"
    width: "56%"
    height: "36%"
---

# FIAP X

## Overview

**Quadro a quadro**

O visor sobre a foto de acesso apresenta a ideia de capturar um instante do vídeo. Na área de envio, três recortes da mesma foto mostram o resultado em sequência. O histórico dá prioridade aos nomes dos arquivos e às ações disponíveis.

- Texto escuro sobre superfícies claras.
- Framboesa para ações e navegação ativa.
- Ícone e texto em cada estado de processamento.

## Colors

Use branco nos controles e na lista, sobre o fundo cinza da área autenticada. O rosa claro destaca o destino do arquivo durante o arraste e o botão de download do ZIP.

## Typography

A Manrope Variable dá mais peso aos títulos e às ações. Use a fonte monoespaçada no contador do visor e algarismos tabulares nos tamanhos e datas dos vídeos.

## Layout

O acesso divide a tela em duas colunas iguais, com formulário de até 398px ou 426px em telas a partir de 1500px. O histórico ocupa até 1100px e o envio até 820px.

Até 850px, a foto passa para cima do formulário, sem visor nem legenda, e os downloads ocupam outra linha. Até 640px, a navegação fica abaixo da marca e a busca ocupa uma linha inteira.

## Elevation & Depth

A sombra do recorte central separa a foto das duas laterais, inclinadas em 13° para lados opostos. No histórico, linhas finas separam os vídeos.

## Shapes

Use cantos arredondados nos controles, borda tracejada no destino do arquivo e etiquetas em formato de cápsula para os estados.

## Components

- **Ações** — Os botões de envio e remoção têm altura mínima de 46px. No acesso, o botão principal ocupa toda a largura e tem pelo menos 52px. Enquanto a operação está em curso, reduza a opacidade do botão para 60%.
- **Campos** — O foco destaca a borda de todo o campo, incluindo os ícones. Botões e links recebem contorno externo de 3px.
- **Navegação** — Uma linha de 3px marca a página atual.
- **Histórico** — Use cinza para “Na fila”, azul para “Processando”, verde para “Concluído” e vermelho para “Falhou”.

## Do's and Don'ts

- **Use** o nome e o tamanho do vídeo no lugar dos recortes após a seleção.
- **Evite** depender só da cor ou da animação para comunicar o estado do vídeo.
