//! `install-addin`: copy the built add-in into Inventor's per-user Addins folder.
//!
//! The add-in is a C# DLL built by `addin/build.ps1`, so it is not inside this program. A release
//! ships it in an `addin` folder next to the program (or next to it directly); this finds it there.

use std::fs;
use std::path::{Path, PathBuf};

/// Every installed file starts with this, which is how a person (or Dutchman) finds them again.
pub const STEM: &str = "dutchman-export-inventor";

/// Files copied into the Addins folder, relative to the source folder.
const FILES: [&str; 3] = [
    "dutchman-export-inventor.dll",
    "dutchman-export-inventor.addin",
    "dutchman-export-inventor-batch.exe",
];

// Shared with the source installer and Inno Setup packaging.
fn layout() -> serde_json::Value {
    serde_json::from_str(include_str!("../../../scripts/install-layout.json"))
        .expect("the installation layout is valid JSON")
}

fn addins_in(appdata: &Path, version: &str) -> PathBuf {
    let layout = layout();
    let relative = layout["addins"].as_str().expect("addins path");
    relative
        .replace("{version}", version)
        .split('/')
        .fold(appdata.to_path_buf(), |path, part| path.join(part))
}

fn default_addins_dir() -> Result<PathBuf, String> {
    if cfg!(target_os = "windows") {
        let appdata = std::env::var_os("APPDATA")
            .ok_or_else(|| "the APPDATA folder is not set".to_string())?;
        Ok(addins_in(
            Path::new(&appdata),
            layout()["defaultVersion"]
                .as_str()
                .expect("default version"),
        ))
    } else {
        Err("Inventor runs on Windows only; pass --app-dir to choose a folder.".to_string())
    }
}

/// Where the built add-in files are: `DUTCHMAN_EXPORT_INVENTOR_ADDIN`, then `addin` beside the
/// program, then the program's own folder.
fn find_source() -> Result<PathBuf, String> {
    let mut candidates: Vec<PathBuf> = Vec::new();
    if let Some(dir) = std::env::var_os("DUTCHMAN_EXPORT_INVENTOR_ADDIN") {
        candidates.push(PathBuf::from(dir));
    }
    if let Ok(exe) = std::env::current_exe() {
        if let Some(dir) = exe.parent() {
            candidates.push(dir.join("addin"));
            candidates.push(dir.to_path_buf());
        }
    }
    candidates
        .into_iter()
        .find(|d| d.join(FILES[0]).is_file() && d.join(FILES[1]).is_file())
        .ok_or_else(|| {
            "the add-in files (dutchman-export-inventor.dll and .addin) were not found next to this program; use the release package."
                .to_string()
        })
}

/// Point the manifest's `<Assembly>` at the installed DLL, whatever it said before.
pub fn rewrite_assembly(manifest: &str, dll: &Path) -> String {
    let open = "<Assembly>";
    let close = "</Assembly>";
    match (manifest.find(open), manifest.find(close)) {
        (Some(a), Some(b)) if a < b => format!(
            "{}{}{}{}{}",
            &manifest[..a],
            open,
            dll.display(),
            close,
            &manifest[b + close.len()..]
        ),
        _ => manifest.to_string(),
    }
}

/// Install the add-in. `Ok(path)` is the Addins folder; `Err` is one sentence saying why nothing
/// was installed.
pub fn install_addin(app_dir: Option<&Path>) -> Result<PathBuf, String> {
    let source = find_source()?;
    let addins = match app_dir {
        Some(dir) => dir.to_path_buf(),
        None => {
            let dir = default_addins_dir()?;
            let product = dir.parent().map(Path::to_path_buf).unwrap_or_default();
            if !product.is_dir() {
                return Err(
                    "Inventor 2016's per-user folder was not found; start Inventor 2016 once, or pass --app-dir."
                        .to_string(),
                );
            }
            dir
        }
    };
    fs::create_dir_all(&addins)
        .map_err(|e| format!("could not create {}: {e}", addins.display()))?;
    for name in FILES {
        let from = source.join(name);
        if !from.is_file() {
            if name.ends_with("-batch.exe") {
                continue; // the test entry point is optional
            }
            return Err(format!("{} is missing from {}", name, source.display()));
        }
        let to = addins.join(name);
        if name.ends_with(".addin") {
            let text = fs::read_to_string(&from)
                .map_err(|e| format!("could not read {}: {e}", from.display()))?;
            let rewritten = rewrite_assembly(&text, &addins.join(FILES[0]));
            fs::write(&to, rewritten)
                .map_err(|e| format!("could not write {}: {e}", to.display()))?;
        } else {
            fs::copy(&from, &to).map_err(|e| format!("could not write {}: {e}", to.display()))?;
        }
    }
    // The add-in looks for the module program beside itself.
    if let Ok(exe) = std::env::current_exe() {
        let to = addins.join(format!("{STEM}.exe"));
        if exe != to {
            let _ = fs::copy(&exe, &to);
        }
    }
    Ok(addins)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn installers_share_the_existing_per_user_location() {
        assert_eq!(
            addins_in(Path::new("profile"), "2016"),
            Path::new("profile")
                .join("Autodesk")
                .join("Inventor 2016")
                .join("Addins")
        );
        assert_eq!(layout()["files"][0], FILES[0]);
        assert_eq!(layout()["files"][1], FILES[1]);
        assert_eq!(layout()["files"][2], FILES[2]);
    }

    #[test]
    fn the_assembly_path_is_rewritten() {
        let m = "<Addin><Assembly>old.dll</Assembly><X/></Addin>";
        let out = rewrite_assembly(m, Path::new("C:/a/b.dll"));
        assert_eq!(out, "<Addin><Assembly>C:/a/b.dll</Assembly><X/></Addin>");
    }

    #[test]
    fn a_manifest_without_an_assembly_is_left_alone() {
        assert_eq!(rewrite_assembly("<Addin/>", Path::new("x")), "<Addin/>");
    }
}
