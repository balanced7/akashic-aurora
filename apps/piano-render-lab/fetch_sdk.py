"""Fetch the pinned, public AMD SDK binaries used by the isolated render lab."""
import argparse
import hashlib
from pathlib import Path
import urllib.request

BASE = "https://raw.githubusercontent.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/v2.4.0/"
FILES = {
    "amd_fidelityfx_loader_dx12.dll": (
        "Kits/FidelityFX/signedbin/amd_fidelityfx_loader_dx12.dll",
        "e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb",
    ),
    "amd_fidelityfx_upscaler_dx12.dll": (
        "Kits/FidelityFX/signedbin/amd_fidelityfx_upscaler_dx12.dll",
        "aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace",
    ),
    "AMD-SDK-LICENSE.md": (
        "docs/license.md",
        "410f9c138e766e846acf2dc93db768198def0293a017d7e3296815b451688dbe",
    ),
}


def fetch(directory: Path) -> None:
    directory.mkdir(parents=True, exist_ok=True)
    for name, (source, expected) in FILES.items():
        target = directory / name
        if target.exists():
            if hashlib.sha256(target.read_bytes()).hexdigest() != expected:
                raise RuntimeError(f"Existing file has a different hash; left unchanged: {target}")
            print(f"Verified {name}")
            continue
        with urllib.request.urlopen(BASE + source, timeout=60) as response:
            data = response.read()
        if hashlib.sha256(data).hexdigest() != expected:
            raise RuntimeError(f"Download hash mismatch: {name}")
        # Exclusive creation also protects a file created concurrently after the check.
        with target.open("xb") as stream:
            stream.write(data)
        print(f"Downloaded and verified {name}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    fetch(parser.parse_args().output.resolve())
