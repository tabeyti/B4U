#!/usr/bin/env bash

set -euo pipefail

P4API_ROOT="${HOME}/.b4u-native/p4api"
CONFIGURATION="Release"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

write_step() {
    printf '\n>> %s\n' "$1"
}

write_success() {
    printf '   [OK] %s\n' "$1"
}

write_error() {
    printf '   [ERROR] %s\n' "$1" >&2
}

usage() {
    cat <<EOF
Usage: ./native/build.sh [options]

Options:
  --p4api-root <path>        Extract location used by setup.sh. Default: ${P4API_ROOT}
  --configuration <value>    Build configuration: Debug or Release. Default: ${CONFIGURATION}
  --help                     Show this help text.
EOF
}

require_command() {
    local command_name="$1"
    local package_hint="$2"

    if command -v "${command_name}" >/dev/null 2>&1; then
        return 0
    fi

    write_error "Missing required command '${command_name}'. Install package '${package_hint}'."
    exit 1
}

require_pkg_config_module() {
    local module="$1"
    local package_hint="$2"

    if pkg-config --exists "${module}"; then
        return 0
    fi

    write_error "Missing pkg-config module '${module}'. Install package '${package_hint}'."
    exit 1
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --p4api-root)
            P4API_ROOT="$2"
            shift 2
            ;;
        --configuration)
            CONFIGURATION="$2"
            shift 2
            ;;
        --help|-h)
            usage
            exit 0
            ;;
        *)
            write_error "Unknown argument: $1"
            usage
            exit 1
            ;;
    esac
done

if [[ "${CONFIGURATION}" != "Debug" && "${CONFIGURATION}" != "Release" ]]; then
    write_error "Unsupported configuration '${CONFIGURATION}'. Use Debug or Release."
    exit 1
fi

write_step "Validating Linux native build prerequisites"
require_command g++ g++
require_command pkg-config pkg-config
require_command ldd libc-bin
require_command nm binutils
require_pkg_config_module openssl libssl-dev
require_pkg_config_module libcurl libcurl4-openssl-dev

if [[ ! -f "${P4API_ROOT}/include/p4/clientapi.h" ]]; then
    write_error "P4API headers not found at ${P4API_ROOT}. Run ./native/setup.sh first."
    exit 1
fi

p4_lib_dir="${P4API_ROOT}/lib"
for required_lib in libclient.a librpc.a libsupp.a; do
    if [[ ! -f "${p4_lib_dir}/${required_lib}" ]]; then
        write_error "Missing ${required_lib} under ${p4_lib_dir}."
        exit 1
    fi
done
if [[ ! -f "${p4_lib_dir}/libp4api.a" ]]; then
    write_error "Missing libp4api.a under ${p4_lib_dir}."
    exit 1
fi
write_success "P4API headers and libraries found"

source_files=(
    "${SCRIPT_DIR}/perforce_native.cpp"
    "${SCRIPT_DIR}/perforce_native_shared.cpp"
    "${SCRIPT_DIR}/json_user.cpp"
    "${SCRIPT_DIR}/native_logging.cpp"
    "${SCRIPT_DIR}/single_connection.cpp"
    "${SCRIPT_DIR}/ticket_utils.cpp"
    "${SCRIPT_DIR}/pool.cpp"
)

for source_file in "${source_files[@]}"; do
    if [[ ! -f "${source_file}" ]]; then
        write_error "Source file not found: ${source_file}"
        exit 1
    fi
done
write_success "Native source files present"

read -r -a pkg_cflags <<<"$(pkg-config --cflags openssl libcurl)"
read -r -a pkg_libs <<<"$(pkg-config --libs openssl libcurl)"

if pkg-config --exists sqlite3; then
    read -r -a sqlite_cflags <<<"$(pkg-config --cflags sqlite3)"
    read -r -a sqlite_libs <<<"$(pkg-config --libs sqlite3)"
else
    sqlite_cflags=()
    sqlite_libs=()
fi

compile_flags=(
    -std=c++17
    -fPIC
    -shared
    -D_GNU_SOURCE
    -DOS_LINUX
    -I"${P4API_ROOT}/include"
    "${pkg_cflags[@]}"
    "${sqlite_cflags[@]}"
)

if [[ "${CONFIGURATION}" == "Debug" ]]; then
    compile_flags+=(-O0 -g -DDEBUG)
else
    compile_flags+=(-O2 -g -DNDEBUG)
fi

linker_flags=(
    -Wl,--start-group
    "${p4_lib_dir}/libclient.a"
    "${p4_lib_dir}/librpc.a"
    "${p4_lib_dir}/libsupp.a"
    "${p4_lib_dir}/libp4api.a"
    -Wl,--end-group
    "${pkg_libs[@]}"
    "${sqlite_libs[@]}"
    -pthread
    -lrt
    -ldl
)

output_path="${SCRIPT_DIR}/libperforce_native.so"

write_step "Building ${output_path} (${CONFIGURATION})"
g++ "${compile_flags[@]}" "${source_files[@]}" "${linker_flags[@]}" -o "${output_path}"
write_success "Built ${output_path}"

write_step "Validating exported symbols"
if ! readelf -Ws "${output_path}" | awk '$4 == "FUNC" && $5 == "GLOBAL" && $8 == "p4_open" { found = 1 } END { exit found ? 0 : 1 }'; then
    write_error "libperforce_native.so does not export p4_open."
    exit 1
fi
write_success "p4_* exports present"

write_step "Inspecting runtime dependencies"
ldd "${output_path}"
