#!/usr/bin/env bash
# Opens or closes the game's port to the local network in ufw, so that phones can reach the server.
set -euo pipefail

port=5203
tag=JeopardyDotNet

dev=$(ip route show default | awk '{print $5; exit}')
if [[ -z $dev ]]; then
    echo "No network connection found." >&2
    exit 1
fi
subnet=$(ip -4 route show dev "$dev" scope link proto kernel | awk '{print $1; exit}')
address=$(ip -4 -o addr show dev "$dev" | awk '{split($4, a, "/"); print a[1]; exit}')

# Rules are found by their comment, so that "off" also removes rules added on another network.
rule_numbers() {
    sudo ufw status numbered | grep "# $tag" | sed -E 's/^\[ *([0-9]+)\].*/\1/' | sort -rn
}

case "${1:-}" in
    on)
        sudo ufw allow from "$subnet" to any port "$port" proto tcp comment "$tag"
        echo "Port $port is open to $subnet."
        echo "Start the server with: dotnet run --project Jeopardy.Server --launch-profile lan"
        echo "Then open the board at http://$address:$port/board"
        ;;
    off)
        for n in $(rule_numbers); do sudo ufw --force delete "$n"; done
        echo "Port $port is closed."
        ;;
    status)
        sudo ufw status | grep "# $tag" || echo "Port $port is closed."
        ;;
    *)
        echo "Usage: $0 on|off|status" >&2
        exit 2
        ;;
esac
