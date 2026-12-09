#!/usr/bin/env bash
# Uninstalls QueryCat (qcat) installed by scripts/install.sh.
#
# Usage: curl -fsSL https://raw.githubusercontent.com/krasninja/querycat/main/scripts/uninstall.sh | bash
#
# - Supported: Linux, macOS. Windows: use scripts/uninstall.ps1.
# - Run as root: removes from /usr/local/bin. Otherwise: removes from ~/.local/bin.
# - Removes qcat and qcat-plugins-proxy binaries.
# - Environment: QCAT_INSTALL_DIR (overrides target directory),
#   QCAT_PURGE=1 (also removes user configuration, installed plugins, caches and auth tokens).

set -eou pipefail

PACKAGES=(qcat qcat-plugins-proxy)

log() { printf '==> %s\n' "$*" >&2; }
warn() { printf 'warning: %s\n' "$*" >&2; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }

case "$(uname -s)" in
    Linux | Darwin) ;;
    MINGW* | MSYS* | CYGWIN*) die "Windows is not supported by this script. Use scripts/uninstall.ps1 instead." ;;
    *) die "Unsupported operating system: $(uname -s)." ;;
esac

# Prints the target directory to stdout (must match install.sh).
choose_install_dir() {
    if [ -n "${QCAT_INSTALL_DIR:-}" ]; then
        printf '%s' "${QCAT_INSTALL_DIR}"
    elif [ "$(id -u)" -eq 0 ]; then
        printf '%s' "/usr/local/bin"
    else
        printf '%s' "${HOME:?HOME is not set}/.local/bin"
    fi
}

# Prints the user data directories used by QueryCat (.NET LocalApplicationData and ApplicationData).
user_data_dirs() {
    local home="${HOME:?HOME is not set}"
    if [ "$(uname -s)" = "Darwin" ]; then
        printf '%s\n' "${home}/Library/Application Support/qcat"
    else
        printf '%s\n' "${XDG_DATA_HOME:-${home}/.local/share}/qcat"
    fi
    printf '%s\n' "${XDG_CONFIG_HOME:-${home}/.config}/qcat"
}

main() {
    local install_dir removed=0 pkg path
    install_dir="$(choose_install_dir)"

    for pkg in "${PACKAGES[@]}"; do
        path="${install_dir}/${pkg}"
        if [ -e "${path}" ] || [ -L "${path}" ]; then
            rm -f "${path}" || die "Cannot remove ${path}. Re-run with sudo or set QCAT_INSTALL_DIR."
            log "Removed ${path}"
            removed=$((removed + 1))
        fi
    done

    if [ "${removed}" -eq 0 ]; then
        warn "QueryCat binaries not found in ${install_dir}."
    fi

    # A system-wide installation is not touched when running as a regular user, and vice versa.
    local remaining
    hash -r
    if remaining="$(command -v qcat 2> /dev/null)"; then
        warn "Another qcat is still on PATH: ${remaining}."
        warn "Remove it with sudo or re-run with QCAT_INSTALL_DIR=$(dirname "${remaining}")."
    fi

    local dir
    if [ "${QCAT_PURGE:-0}" = "1" ]; then
        while IFS= read -r dir; do
            if [ -d "${dir}" ]; then
                rm -rf "${dir}"
                log "Removed ${dir}"
            fi
        done < <(user_data_dirs)
    else
        while IFS= read -r dir; do
            if [ -d "${dir}" ]; then
                log "Kept user data in ${dir} (set QCAT_PURGE=1 to remove it)."
            fi
        done < <(user_data_dirs)
    fi

    log "QueryCat uninstalled."
}

main "$@"
