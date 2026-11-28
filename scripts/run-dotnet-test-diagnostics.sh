#!/usr/bin/env bash
# Runs the existing test command with optional resource observations, without
# recording arguments or environment values. Linux metrics are read-only.
set -uo pipefail

if [[ $# -eq 0 || -z "${TEST_DIAGNOSTICS_DIRECTORY:-}" ]]; then
  echo 'Test diagnostics require an output directory and a command.' >&2
  exit 2
fi

diagnostics_directory="$TEST_DIAGNOSTICS_DIRECTORY"
mkdir -p "$diagnostics_directory"
process_file="$diagnostics_directory/process-memory.tsv"
cgroup_file="$diagnostics_directory/cgroup-memory.log"
status_file="$diagnostics_directory/process-status.log"
printf 'utc\tphase\tpid\tppid\trss_kib\thigh_water_kib\tname\n' > "$process_file"
printf 'utc\tphase\tscope\tmetric\tvalue\n' > "$cgroup_file"
printf 'Resource sampling interval: 5 seconds\n' > "$status_file"

cgroup_directory=''
cgroup_mount=''
if [[ -r /proc/self/cgroup && -r /proc/self/mountinfo ]]; then
  cgroup_path=''
  while IFS=: read -r hierarchy controllers membership; do
    if [[ "$hierarchy" == '0' && -z "$controllers" ]]; then
      cgroup_path="$membership"
      break
    fi
  done < /proc/self/cgroup

  while IFS= read -r mount_line; do
    if [[ "$mount_line" == *' - cgroup2 '* ]]; then
      read -r -a mount_fields <<< "$mount_line"
      mount_root="${mount_fields[3]}"
      cgroup_mount="${mount_fields[4]}"
      mount_root="${mount_root//\\040/ }"
      cgroup_mount="${cgroup_mount//\\040/ }"
      if [[ "$mount_root" == '/' ]]; then
        cgroup_directory="$cgroup_mount$cgroup_path"
      elif [[ "$cgroup_path" == "$mount_root" || "$cgroup_path" == "$mount_root/"* ]]; then
        cgroup_directory="$cgroup_mount${cgroup_path#"$mount_root"}"
      fi
      if [[ ! -r "$cgroup_directory/memory.current" && -r "$cgroup_mount/memory.current" ]]; then
        cgroup_directory="$cgroup_mount"
        printf 'Using visible cgroup mount; process membership is namespace-relative.\n' >> "$status_file"
      fi
      break
    fi
  done < /proc/self/mountinfo
fi

cgroup_directory="${cgroup_directory%/}"
cgroup_mount="${cgroup_mount%/}"
if [[ ! -r /proc/self/status ]]; then
  printf 'Linux process memory unavailable on this runner.\n' >> "$status_file"
fi
if [[ -z "$cgroup_directory" || ! -r "$cgroup_directory/memory.current" ]]; then
  cgroup_directory=''
  printf 'Readable cgroup v2 memory controller unavailable on this runner.\n' >> "$status_file"
fi

if (( BASH_VERSINFO[0] < 4 )) || [[ ! -r /proc/self/status ]]; then
  printf 'Direct execution: resource sampling requires Linux /proc and Bash 4 or newer.\n' >> "$status_file"
  exec "$@"
fi

command_pid=''
command_group=''
sampler_pid=''

sample_processes() {
  local timestamp="$1" phase="$2" process_directory pid key value parent rss high_water name changed
  local -A parents=() resident=() high_waters=() names=() selected=()
  [[ -n "$command_pid" && -r /proc/self/status ]] || return 0

  for process_directory in /proc/[0-9]*; do
    pid="${process_directory##*/}"
    parent='' rss='0' high_water='0' name=''
    while IFS=: read -r key value; do
      case "$key" in
        PPid) parent="${value//[[:space:]]/}" ;;
        VmRSS) rss="${value//[!0-9]/}" ;;
        VmHWM) high_water="${value//[!0-9]/}" ;;
        Name) name="${value#"${value%%[![:space:]]*}"}" ;;
      esac
    done < "$process_directory/status" 2>/dev/null || continue
    [[ -n "$parent" ]] || continue
    parents[$pid]="$parent"
    resident[$pid]="$rss"
    high_waters[$pid]="$high_water"
    names[$pid]="$name"
  done

  selected[$command_pid]=1
  changed=true
  while [[ "$changed" == 'true' ]]; do
    changed=false
    for pid in "${!parents[@]}"; do
      if [[ -n "${selected[${parents[$pid]}]:-}" && -z "${selected[$pid]:-}" ]]; then
        selected[$pid]=1
        changed=true
      fi
    done
  done
  for pid in "${!parents[@]}"; do
    if [[ -n "${selected[$pid]:-}" ]]; then
      printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$timestamp" "$phase" "$pid" "${parents[$pid]}" "${resident[$pid]}" "${high_waters[$pid]}" "${names[$pid]}" >> "$process_file"
    fi
  done
}

sample_cgroups() {
  local timestamp="$1" phase="$2" scope="$cgroup_directory" metric key value
  [[ -n "$scope" ]] || return 0
  while :; do
    for metric in memory.current memory.peak memory.max memory.events memory.events.local; do
      [[ -r "$scope/$metric" ]] || continue
      while read -r key value; do
        if [[ -n "$value" ]]; then
          printf '%s\t%s\t%s\t%s.%s\t%s\n' "$timestamp" "$phase" "$scope" "$metric" "$key" "$value" >> "$cgroup_file"
        else
          printf '%s\t%s\t%s\t%s\t%s\n' "$timestamp" "$phase" "$scope" "$metric" "$key" >> "$cgroup_file"
        fi
      done < "$scope/$metric"
    done
    [[ "$scope" != "$cgroup_mount" && "$scope" == "$cgroup_mount/"* ]] || break
    scope="${scope%/*}"
  done
}

sample() {
  local timestamp
  timestamp="$(date -u '+%Y-%m-%dT%H:%M:%SZ')"
  sample_processes "$timestamp" "$1"
  sample_cgroups "$timestamp" "$1"
}

monitor() {
  local sleeper_pid=''
  stop_monitor() {
    if [[ -n "$sleeper_pid" ]]; then
      kill "$sleeper_pid" 2>/dev/null || true
      wait "$sleeper_pid" 2>/dev/null || true
    fi
    exit 0
  }
  trap stop_monitor TERM INT
  while :; do
    sample sample
    sleep 5 &
    sleeper_pid=$!
    wait "$sleeper_pid" || true
    sleeper_pid=''
  done
}

finish() {
  local result=$?
  trap - EXIT
  if [[ -n "$sampler_pid" ]]; then
    kill "$sampler_pid" 2>/dev/null || true
    wait "$sampler_pid" 2>/dev/null || true
  fi
  sample final
  printf 'Test command exit status: %s\n' "$result" >> "$status_file"
  exit "$result"
}

owned_descendants() {
  local pid="$1" children='' child
  if [[ -r "/proc/$pid/task/$pid/children" ]]; then
    read -r children < "/proc/$pid/task/$pid/children" || true
    for child in $children; do
      owned_descendants "$child"
    done
  fi
  printf '%s\n' "$pid"
}

cancel_command() {
  local signal="$1" result="$2" attempt pid alive
  local -a targets=()
  trap '' TERM INT
  if [[ -n "$command_group" ]]; then
    targets=("-$command_group")
  else
    mapfile -t targets < <(owned_descendants "$command_pid")
  fi
  kill "-$signal" -- "${targets[@]}" 2>/dev/null || true
  # A test process can ignore a signal. Bound cancellation before reaping it;
  # every target is our isolated command group or a captured descendant PID.
  for attempt in {1..50}; do
    alive=false
    for pid in "${targets[@]}"; do
      if kill -0 -- "$pid" 2>/dev/null; then
        alive=true
      fi
    done
    [[ "$alive" == 'true' ]] || break
    sleep 0.1
  done
  kill -KILL -- "${targets[@]}" 2>/dev/null || true
  wait "$command_pid" 2>/dev/null || true
  exit "$result"
}

sample initial
trap finish EXIT
trap 'cancel_command TERM 143' TERM
trap 'cancel_command INT 130' INT
if command -v setsid >/dev/null 2>&1; then
  # Job control is disabled so the background child is not already a group
  # leader: setsid can exec the command with its PID as the new group ID.
  set +m
  setsid "$@" &
  command_pid=$!
  command_group="$command_pid"
else
  "$@" &
  command_pid=$!
  printf 'setsid unavailable; cancellation uses captured descendant PIDs.\n' >> "$status_file"
fi
printf 'Test command PID: %s\n' "$command_pid" >> "$status_file"
if [[ -n "$command_group" ]]; then
  printf 'Owned command process group: %s\n' "$command_group" >> "$status_file"
fi
monitor &
sampler_pid=$!
printf 'Sampler PID: %s\n' "$sampler_pid" >> "$status_file"
wait "$command_pid"
exit "$?"
