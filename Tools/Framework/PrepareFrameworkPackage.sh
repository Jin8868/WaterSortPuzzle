#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
framework_path="${1:-$repo_root/../AlloyFramework}"
package_root="$repo_root/LocalPackages"
package_path="$package_root/com.alloy.framework"
staging_path="$package_root/.alloy-package-staging"
incoming_path="$staging_path/incoming"
backup_path="$staging_path/previous"

mkdir -p "$package_root"
# The fixed staging directory also prevents overlapping package refreshes.
mkdir "$staging_path"
cleanup() {
  # Preserve the old package for recovery if replacing and restoring it both failed.
  if [[ -d "$package_path" || ! -d "$backup_path" ]]; then
    rm -rf -- "$staging_path"
  fi
}
trap cleanup EXIT

mkdir "$incoming_path"
paths=(.)
if [[ ! -f "$repo_root/UnityProj/Assets/Scripts/Bootstrap/Wwise/Game.Wwise.asmdef" ]]; then
  paths+=(':(exclude)Runtime/AudioWwise' ':(exclude)Runtime/AudioWwise.meta'
    ':(exclude)Editor/WwiseAudio' ':(exclude)Editor/WwiseAudio.meta' ':(exclude)Tools~/Wwise')
fi
git -C "$framework_path" archive --format=tar HEAD -- "${paths[@]}" | tar -xf - -C "$incoming_path"
test -f "$incoming_path/package.json"
mkdir -p "$incoming_path/Tools~/Modules"
for file in Editor/FrameworkModuleWindow.cs Editor/FrameworkModuleWindow.cs.meta Tools~/Modules/ModuleTransaction.ps1; do
  cp "$framework_path/$file" "$incoming_path/$file"
done
git -C "$repo_root" apply --directory=LocalPackages/.alloy-package-staging/incoming Tools/Framework/GMEntryFPS.patch

if [[ -e "$package_path" ]]; then
  mv -- "$package_path" "$backup_path"
fi
if ! mv -- "$incoming_path" "$package_path"; then
  if [[ -e "$backup_path" ]]; then
    mv -- "$backup_path" "$package_path"
  fi
  exit 1
fi

echo "Local framework package: $package_path"
