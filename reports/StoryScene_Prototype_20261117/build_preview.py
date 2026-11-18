from pathlib import Path
import subprocess, sys
HERE=Path(__file__).resolve().parent
NODE='C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/bin/node.exe'
subprocess.run([sys.executable,str(HERE/'native/build_font.py')],check=True)
subprocess.run([NODE,str(HERE/'native/build_assets.cjs')],check=True)
subprocess.run([NODE,str(HERE/'native/render_previews.cjs')],check=True)
subprocess.run([NODE,str(HERE/'native/finish.cjs')],check=True)
