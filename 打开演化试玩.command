#!/bin/zsh
set -e
ecology_root="${0:A:h}"
ecology_app="$ecology_root/Game/EvolutionOrganismDemo.app"
if [[ ! -d "$ecology_app" ]]; then
  ecology_app="$ecology_root/v1/evolution-organism/Builds/EvolutionOrganismDemo.app"
fi
if [[ ! -d "$ecology_app" ]]; then
  print -u2 "未找到游戏。请从 GitHub 的 v0.20.0 Release 下载游戏包并解压，或使用 Unity 重新构建。"
  exit 1
fi
ecology_app="${ecology_app:A}"
ecology_info="$ecology_app/Contents/Resources/Data/app.info"
if [[ ! -r "$ecology_info" ]]; then
  print -u2 "游戏包缺少应用信息，请完整解压游戏包或重新构建。"
  exit 1
fi
ecology_info_text="$(< "$ecology_info")"
ecology_metadata=("${(@f)ecology_info_text}")
ecology_company="${ecology_metadata[1]%$'\r'}"
ecology_product="${ecology_metadata[2]%$'\r'}"
if [[ -z "$ecology_company" || -z "$ecology_product" ||
      "$ecology_company" == */* || "$ecology_product" == */* ||
      "$ecology_company" == (.|..) || "$ecology_product" == (.|..) ]]; then
  print -u2 "游戏包中的公司名或产品名无效，请完整解压游戏包或重新构建。"
  exit 1
fi
ecology_base="$HOME/Library/Application Support/$ecology_company/$ecology_product"
ecology_data="$ecology_base/v19-playground"
mkdir -p "$ecology_data"
if [[ ! -f "$ecology_data/initial-world.json" ]]; then
  cp "$ecology_root/Playgrounds/v17-initial-world.json" "$ecology_data/initial-world.json"
fi
# Upgrade by copying the previous playground; its original world stays intact.
if [[ ! -f "$ecology_data/world.json" && ! -f "$ecology_data/world.json.bak" ]]; then
  for ecology_previous in v18-playground v17-playground; do
    ecology_source="$ecology_base/$ecology_previous/world.json"
    if [[ -f "$ecology_source.session" ]]; then
      ecology_selected="$(cat "$ecology_source.session")"
      if [[ "$ecology_selected" == world-new-*.json && "$ecology_selected" != */* && ( -f "$ecology_base/$ecology_previous/$ecology_selected" || -f "$ecology_base/$ecology_previous/$ecology_selected.bak" ) ]]; then
        ecology_source="$ecology_base/$ecology_previous/$ecology_selected"
      fi
    fi
    if [[ -f "$ecology_source" || -f "$ecology_source.bak" ]]; then
      if [[ -f "$ecology_source" ]]; then cp "$ecology_source" "$ecology_data/world.json"; fi
      if [[ -f "$ecology_source.bak" ]]; then cp "$ecology_source.bak" "$ecology_data/world.json.bak"; fi
      break
    fi
  done
fi
open -a "$ecology_app" --args -ecology-world "$ecology_data/world.json" -ecology-preview-source "$ecology_data/initial-world.json" -logFile "$ecology_data/player.log" -screen-width 1600 -screen-height 1000 -screen-fullscreen 0
