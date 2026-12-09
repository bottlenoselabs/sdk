#!/usr/bin/env bash

host_rid() {
    local os arch

    case "$(uname -s)" in
        Darwin) os="osx" ;;
        Linux) os="linux" ;;
        MINGW* | MSYS* | CYGWIN*) os="win" ;;
        *) echo "host-rid.sh: unsupported operating system '$(uname -s)'" >&2; return 1 ;;
    esac

    case "$(uname -m)" in
        x86_64 | amd64) arch="x64" ;;
        arm64 | aarch64) arch="arm64" ;;
        *) echo "host-rid.sh: unsupported CPU architecture '$(uname -m)'" >&2; return 1 ;;
    esac

    if [[ "$os" == "osx" && "$arch" == "x64" && "$(sysctl -n sysctl.proc_translated 2> /dev/null)" == "1" ]]; then
        arch="arm64"
    fi

    echo "$os-$arch"
}

if [[ "${BASH_SOURCE[0]}" == "$0" ]]; then
    host_rid
else
    if HOST_RID="$(host_rid)"; then
        HOST_RID_OS="${HOST_RID%%-*}"
        HOST_RID_ARCH="${HOST_RID#*-}"
        export HOST_RID HOST_RID_OS HOST_RID_ARCH
    else
        unset HOST_RID HOST_RID_OS HOST_RID_ARCH
        return 1
    fi
fi
