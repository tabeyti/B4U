#!/usr/bin/env bash

set -euo pipefail

PERFORCE_RELEASE_VERSION="r25.2"
P4API_URI=""
P4API_SHA256=""
P4API_ROOT="${HOME}/.b4u-native/p4api"
FORCE=0
SKIP_DOCS=0

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
TMP_ROOT="${REPO_ROOT}/tmp"

write_step() {
    printf '\n>> %s\n' "$1"
}

write_success() {
    printf '   [OK] %s\n' "$1"
}

write_skip() {
    printf '   [SKIP] %s\n' "$1"
}

write_error() {
    printf '   [ERROR] %s\n' "$1" >&2
}

usage() {
    cat <<EOF
Usage: ./native/setup.sh [options]

Options:
  --perforce-release-version <value>  Perforce release segment. Default: ${PERFORCE_RELEASE_VERSION}
  --p4api-uri <value>                 Explicit P4API archive path or URL.
  --p4api-sha256 <value>              Optional SHA256 to verify the P4API archive.
  --p4api-root <path>                 Extract location. Default: ${P4API_ROOT}
  --force                             Re-download and overwrite existing artifacts.
  --skip-docs                         Skip Swarm/P4V HTML doc downloads.
  --help                              Show this help text.
EOF
}

test_p4api_valid() {
    local root="$1"
    [[ -f "${root}/include/p4/clientapi.h" && -f "${root}/lib/libclient.a" ]]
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

download_file() {
    local uri="$1"
    local destination="$2"
    curl --fail --location --silent --show-error "${uri}" --output "${destination}"
}

verify_sha256() {
    local expected="$1"
    local path="$2"
    local actual

    actual="$(sha256sum "${path}" | awk '{ print $1 }')"
    if [[ "${actual}" != "${expected}" ]]; then
        write_error "SHA256 mismatch for ${path}. Expected ${expected}, got ${actual}."
        exit 1
    fi
}

extract_archive() {
    local archive_path="$1"
    local destination="$2"

    mkdir -p "${destination}"

    case "${archive_path}" in
        *.tar.gz|*.tgz)
            tar -xzf "${archive_path}" -C "${destination}"
            ;;
        *.zip)
            unzip -q -o "${archive_path}" -d "${destination}"
            ;;
        *)
            write_error "Unsupported archive type: ${archive_path}"
            exit 1
            ;;
    esac
}

download_first_available_p4api() {
    local destination="$1"
    local chosen_uri=""
    local uri_candidates=(
        "https://ftp.perforce.com/pub/perforce/${PERFORCE_RELEASE_VERSION}/bin.linux26x86_64/p4api-glibc2.12-openssl3.tgz"
        "https://ftp.perforce.com/pub/perforce/${PERFORCE_RELEASE_VERSION}/bin.linux26x86_64/p4api-glibc2.3-openssl3.tgz"
        "https://ftp.perforce.com/pub/perforce/${PERFORCE_RELEASE_VERSION}/bin.linux26x86_64/p4api-glibc2.12-openssl1.1.1.tgz"
        "https://ftp.perforce.com/pub/perforce/${PERFORCE_RELEASE_VERSION}/bin.linux26x86_64/p4api-glibc2.3-openssl1.1.1.tgz"
        "https://ftp.perforce.com/perforce/${PERFORCE_RELEASE_VERSION}/bin.linux26x86_64/p4api-glibc2.12-openssl3.tgz"
        "https://ftp.perforce.com/perforce/${PERFORCE_RELEASE_VERSION}/bin.linux26x86_64/p4api-glibc2.3-openssl3.tgz"
    )

    for uri in "${uri_candidates[@]}"; do
        if download_file "${uri}" "${destination}"; then
            chosen_uri="${uri}"
            break
        fi
    done

    if [[ -z "${chosen_uri}" ]]; then
        write_error "Unable to download a Linux P4API archive for ${PERFORCE_RELEASE_VERSION}."
        write_error "Pass --p4api-uri with a valid archive from https://www.perforce.com/downloads/helix-core-c-cpp-api."
        exit 1
    fi

    write_success "Downloaded P4API from ${chosen_uri}"
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --perforce-release-version)
            PERFORCE_RELEASE_VERSION="$2"
            shift 2
            ;;
        --p4api-uri)
            P4API_URI="$2"
            shift 2
            ;;
        --p4api-sha256)
            P4API_SHA256="$2"
            shift 2
            ;;
        --p4api-root)
            P4API_ROOT="$2"
            shift 2
            ;;
        --force)
            FORCE=1
            shift
            ;;
        --skip-docs)
            SKIP_DOCS=1
            shift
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

write_step "Validating Linux build prerequisites"
require_command curl curl
require_command tar tar
require_command unzip unzip
require_command sha256sum coreutils
require_command g++ g++
require_command pkg-config pkg-config
require_pkg_config_module openssl libssl-dev
require_pkg_config_module libcurl libcurl4-openssl-dev
write_success "System toolchain and dev packages are available"

write_step "Checking P4API SDK at ${P4API_ROOT}"
if [[ ${FORCE} -eq 0 ]] && test_p4api_valid "${P4API_ROOT}"; then
    write_skip "P4API already installed and valid"
else
    cache_dir="$(dirname "${P4API_ROOT}")"
    mkdir -p "${cache_dir}"

    temp_dir="$(mktemp -d)"
    archive_path=""

    if [[ -n "${P4API_URI}" ]]; then
        if [[ "${P4API_URI}" =~ ^https?:// ]]; then
            archive_name="$(basename "${P4API_URI%%\?*}")"
            archive_path="${temp_dir}/${archive_name}"
            write_step "Downloading P4API from ${P4API_URI}"
            download_file "${P4API_URI}" "${archive_path}"
        else
            archive_name="$(basename "${P4API_URI}")"
            archive_path="${temp_dir}/${archive_name}"
            write_step "Using local P4API archive ${P4API_URI}"
            cp "${P4API_URI}" "${archive_path}"
        fi
    else
        archive_path="${temp_dir}/p4api.tgz"
        write_step "Resolving default Linux P4API archive"
        download_first_available_p4api "${archive_path}"
    fi

    if [[ -n "${P4API_SHA256}" ]]; then
        verify_sha256 "${P4API_SHA256}" "${archive_path}"
        write_success "SHA256 verified"
    fi

    extract_root="${temp_dir}/extract"
    extract_archive "${archive_path}" "${extract_root}"

    source_root="${extract_root}"
    shopt -s nullglob
    candidates=("${extract_root}"/*)
    shopt -u nullglob
    if [[ ${#candidates[@]} -eq 1 && -d "${candidates[0]}" && -d "${candidates[0]}/include" ]]; then
        source_root="${candidates[0]}"
    fi

    rm -rf "${P4API_ROOT}"
    mv "${source_root}" "${P4API_ROOT}"

    if ! test_p4api_valid "${P4API_ROOT}"; then
        write_error "Extracted archive does not contain the expected P4API layout."
        exit 1
    fi

    rm -rf "${temp_dir}"
    write_success "P4API extracted to ${P4API_ROOT}"
fi

if [[ ${SKIP_DOCS} -eq 1 ]]; then
    write_step "Skipping Perforce HTML documentation download"
else
    write_step "Downloading Perforce documentation to ${TMP_ROOT}"
    mkdir -p "${TMP_ROOT}"

    docs=(
        "swarm_html|https://ftp.perforce.com/perforce/${PERFORCE_RELEASE_VERSION}/doc/manuals/swarm_html.zip|${TMP_ROOT}/swarm_html"
        "p4v_html|https://ftp.perforce.com/perforce/${PERFORCE_RELEASE_VERSION}/doc/manuals/p4v_html.zip|${TMP_ROOT}/p4v_html"
    )

    for doc_entry in "${docs[@]}"; do
        IFS='|' read -r doc_name doc_uri doc_destination <<<"${doc_entry}"

        if [[ ${FORCE} -eq 0 && -d "${doc_destination}" ]] && find "${doc_destination}" -mindepth 1 -print -quit | grep -q .; then
            write_skip "${doc_name} docs already extracted"
            continue
        fi

        temp_doc_dir="$(mktemp -d)"
        archive_path="${temp_doc_dir}/${doc_name}.zip"
        download_file "${doc_uri}" "${archive_path}"
        rm -rf "${doc_destination}"
        mkdir -p "${doc_destination}"
        extract_archive "${archive_path}" "${doc_destination}"
        rm -rf "${temp_doc_dir}"
        write_success "Extracted ${doc_name} docs to ${doc_destination}"
    done
fi

write_step "Summary"
printf '   P4API:  %s\n' "${P4API_ROOT}"
printf '   Docs:   %s\n' "${TMP_ROOT}"
printf '   Next:   ./native/build.sh --p4api-root "%s"\n' "${P4API_ROOT}"
