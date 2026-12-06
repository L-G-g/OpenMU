#!/usr/bin/env bash
# Rebranding PeroniaMU -> RebuildMu (2026-12-06). Se puede correr varias veces sin romper nada:
# aplica el mismo cambio a ramas viejas despues de mergear master. Correr desde la raiz del repo.
#
# A proposito NO cambia: peronia/openmu (imagen Docker, decidido por Gabi) ni D:\MuPeronia (carpeta de
# la PC de Gabi, la renombra el). El dominio pasa a rebuildmu.duckdns.org y la cookie/clave del portal a
# rebuildmu_session / RebuildMuPortal.
set -euo pipefail

# Archivos con nombre viejo.
if [ -e client-mods/camera3d/src/ui/peroniaui.h ]; then git mv client-mods/camera3d/src/ui/peroniaui.h client-mods/camera3d/src/ui/rebuildui.h; fi
if [ -e client-mods/camera3d/src/ui/peroniaui.cpp ]; then git mv client-mods/camera3d/src/ui/peroniaui.cpp client-mods/camera3d/src/ui/rebuildui.cpp; fi
if [ -d deploy/peronia-portal ]; then git mv deploy/peronia-portal deploy/rebuildmu-portal; fi

files=$(git grep -I -l -E 'PeroniaMU|PeroniaUi|peroniaui|PERONIA MU|PeroniaPrices|AddPeroniaPortal|peronia-portal|Peronia changes|peroniamu[.]duckdns|peronia_session|"PeroniaPortal"' -- ':!tools/rebrand' ':!deploy/rebuildmu-portal/cambio-de-dominio.md' || true)
[ -z "$files" ] && { echo "Nada que cambiar."; exit 0; }

# La seccion vieja [PeroniaUi] del ini se protege y se re-pone despues (respaldo en rebuildui.cpp).
echo "$files" | xargs sed -i \
  -e 's/"PeroniaUi"/"__OLD_UI_SECTION__"/g' \
  -e 's/\[PeroniaUi\]/[__OLD_UI_SECTION__]/g' \
  -e 's/PERONIA MU/REBUILD MU/g' \
  -e 's/PeroniaMU/RebuildMu/g' \
  -e 's/PeroniaUi/RebuildUi/g' \
  -e 's/peroniaui/rebuildui/g' \
  -e 's/PeroniaPrices/RebuildMuPrices/g' \
  -e 's/AddPeroniaPortal/AddRebuildMuPortal/g' \
  -e 's/peronia-portal/rebuildmu-portal/g' \
  -e 's/Peronia changes/RebuildMu changes/g' \
  -e 's/peroniamu\.duckdns\.org/rebuildmu.duckdns.org/g' \
  -e 's/"peronia_session"/"rebuildmu_session"/g' \
  -e 's/"PeroniaPortal"/"RebuildMuPortal"/g' \
  -e 's/"__OLD_UI_SECTION__"/"PeroniaUi"/g' \
  -e 's/\[__OLD_UI_SECTION__\]/[PeroniaUi]/g'

echo "Quedan (deberian ser solo cosas vivas):"
git grep -n -I -i peronia -- ':!tools/rebrand' ':!deploy/rebuildmu-portal/cambio-de-dominio.md' || true
