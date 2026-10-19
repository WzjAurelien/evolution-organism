#!/bin/zsh
set -e
ecology_root="${0:A:h}"
ecology_app="$ecology_root/v1/evolution-organism/Builds/EvolutionOrganismDemo.app"
ecology_data="$HOME/Library/Application Support/Zijin/Evolution Organism Demo/v17-playground"
mkdir -p "$ecology_data"
if [[ ! -f "$ecology_data/initial-world.json" ]]; then
  cp "$ecology_root/Playgrounds/v17-initial-world.json" "$ecology_data/initial-world.json"
fi
open -a "$ecology_app" --args -ecology-world "$ecology_data/world.json" -ecology-preview-source "$ecology_data/initial-world.json" -logFile "$ecology_data/player.log" -screen-width 1600 -screen-height 1000 -screen-fullscreen 0
