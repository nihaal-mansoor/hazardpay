#!/bin/bash
"/c/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -P "E:/Code/Game/tools/blender/references/refs_run.py" -- "$@" 2>&1 | grep -E "rror|Traceback|DONE|STYLE|File .*line" | head -40
