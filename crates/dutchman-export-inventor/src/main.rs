//! The Dutchman cad-exporter module program for Inventor.
//!
//! Subcommands: `info`, `install-addin`, `open-docs`, `emit`, `validate`.

mod edge_bodies;
mod install;
mod relations;
mod validate;

use clap::{Parser, Subcommand};
use serde_json::{json, Value};
use std::path::{Path, PathBuf};
use std::process::{Command, ExitCode};

const HOMEPAGE: &str = "https://github.com/dutchman-cad/dutchman-export-inventor";

#[derive(Parser)]
#[command(
    name = "dutchman-export-inventor",
    version,
    about = "Export an Inventor feature history to a SolidCraft command script"
)]
struct Cli {
    #[command(subcommand)]
    command: Cmd,
}

#[derive(Subcommand)]
enum Cmd {
    /// Print what this module is (Dutchman reads this).
    Info {
        #[arg(long)]
        json: bool,
    },
    /// Copy the Inventor add-in into the Inventor Addins folder.
    InstallAddin {
        /// Use this folder as the Inventor Addins folder instead of the per-user one.
        #[arg(long)]
        app_dir: Option<PathBuf>,
        #[arg(long)]
        json: bool,
    },
    /// Open the project homepage.
    OpenDocs,
    /// Turn a model file into a SolidCraft command script.
    Emit {
        model: PathBuf,
        #[arg(short = 'o', long = "output")]
        output: PathBuf,
        /// SolidCraft executable selection retained for compatibility; build probes its schema.
        #[arg(long)]
        solidcraft_cli: Option<PathBuf>,
    },
    /// Build a script and apply placement visibility.
    Build {
        script: PathBuf,
        #[arg(short, long)]
        output: PathBuf,
        #[arg(long)]
        solidcraft_cli: Option<PathBuf>,
    },
    /// Build a script in SolidCraft and compare each body with the model.
    Validate {
        model: PathBuf,
        script: PathBuf,
        /// Path to solidcraft-cli (default: $SOLIDCRAFT_CLI, then PATH).
        #[arg(long)]
        solidcraft_cli: Option<PathBuf>,
    },
}

fn info() -> Value {
    json!({
        "schema": "dutchman.module-info/1",
        "name": "export-inventor",
        "kind": "cad-exporter",
        "interface": 1,
        "version": env!("CARGO_PKG_VERSION"),
        "app": "inventor",
        "title": "Inventor exporter",
        "author": "Dutchman contributors",
        "homepage": HOMEPAGE,
        "license": "Apache-2.0",
    })
}

fn read_json(path: &Path) -> Result<Value, String> {
    let text = std::fs::read_to_string(path)
        .map_err(|e| format!("cannot read {}: {e}", path.display()))?;
    serde_json::from_str(&text).map_err(|e| format!("{} is not valid JSON: {e}", path.display()))
}

/// Saves the finished shapes the script reads (STEP and mesh files) next to it, under the script's
/// own name, so two exports in one folder don't share them.
fn write_sidecars(emitted: &mut solidcraft_emit::Emitted, output: &Path) -> Result<(), String> {
    let parent = output.parent().unwrap_or_else(|| Path::new("."));
    let stem = output
        .file_name()
        .and_then(|s| s.to_str())
        .ok_or("output filename is not UTF-8")?;
    for sidecar in &emitted.sidecars {
        let relative = format!("{stem}.{}", sidecar.path);
        for command in emitted.script["commands"]
            .as_array_mut()
            .ok_or("the emitted script has no command list")?
        {
            if matches!(
                command["command"].as_str(),
                Some("file.insert_step" | "file.insert_mesh")
            ) && command["params"]["path"] == sidecar.path
            {
                command["params"]["path"] = json!(relative);
            }
        }
        let destination = parent.join(&relative);
        if let Some(directory) = destination.parent() {
            std::fs::create_dir_all(directory)
                .map_err(|e| format!("cannot create the folder for stored shapes: {e}"))?;
        }
        std::fs::write(destination, &sidecar.text)
            .map_err(|e| format!("cannot write stored shape {}: {e}", sidecar.path))?;
    }
    Ok(())
}

/// SolidCraft reads a script's stored shapes relative to its working folder, so it runs from the
/// script's folder. The other paths are made absolute first.
fn in_script_folder(cli: &Path, script: &Path) -> Result<Command, String> {
    let cli = if cli.components().count() > 1 {
        absolute(cli)?
    } else {
        cli.to_path_buf()
    };
    let mut command = Command::new(cli);
    if let Some(folder) = absolute(script)?.parent() {
        command.current_dir(folder);
    }
    Ok(command)
}

fn absolute(path: &Path) -> Result<PathBuf, String> {
    let here = std::env::current_dir().map_err(|e| format!("cannot read this folder: {e}"))?;
    Ok(here.join(path))
}

fn run_emit(model: &Path, output: &Path, _cli: Option<PathBuf>) -> Result<(), String> {
    let model = read_json(model)?;
    let mut emitted = solidcraft_emit::emit(&model)?;
    if let Some(commands) = emitted.script["commands"].as_array_mut() {
        edge_bodies::name(commands, &emitted.single_body_parts);
    }
    write_sidecars(&mut emitted, output)?;
    for note in &emitted.infos {
        eprintln!("warning: {note}");
    }
    for w in &emitted.warnings {
        eprintln!("warning: {w}");
    }
    let mut text = serde_json::to_string_pretty(&emitted.script).map_err(|e| e.to_string())?;
    text.push('\n');
    std::fs::write(output, text).map_err(|e| format!("cannot write {}: {e}", output.display()))
}

fn run_build(script: &Path, output: &Path, cli: Option<PathBuf>) -> Result<(), String> {
    // Beside the design, so that the finished file only changes its name, on whatever drive it is.
    let output = absolute(output)?;
    let scratch = relations::Scratch::new(&output)?;
    let saved = scratch
        .0
        .join(output.file_name().ok_or("missing output filename")?);
    run_build_staged(script, &saved, cli)?;
    scratch.publish(&output)
}

fn run_build_staged(script: &Path, output: &Path, cli: Option<PathBuf>) -> Result<(), String> {
    let cli = cli
        .or_else(|| std::env::var_os("SOLIDCRAFT_CLI").map(PathBuf::from))
        .unwrap_or_else(|| PathBuf::from("solidcraft-cli"));
    let input = read_json(script)?;
    let visibility = input.get("occurrence_visibility");
    let supports_paths = visibility.is_some()
        && Command::new(&cli)
            .args(["commands", "--id", "browser.visibility"])
            .output()
            .ok()
            .filter(|out| out.status.success())
            .and_then(|out| serde_json::from_slice::<Value>(&out.stdout).ok())
            .is_some_and(|schema| schema["input"]["properties"].get("paths").is_some());
    let run = |path: &Path, second: bool, results: bool| -> Result<Value, String> {
        let mut input = read_json(path)?;
        let mut kept: Vec<usize> = (0..input["commands"]
            .as_array()
            .ok_or("missing commands")?
            .len())
            .collect();
        let mut retries = 0;
        let scratch = relations::Scratch::new(&absolute(output)?)?;
        loop {
            let attempt = scratch.0.join("commands.json");
            std::fs::write(
                &attempt,
                serde_json::to_vec(&input).map_err(|e| e.to_string())?,
            )
            .map_err(|e| e.to_string())?;
            let output = absolute(output)?;
            let mut command = in_script_folder(&cli, script)?;
            command.arg("run").arg(absolute(&attempt)?);
            if second {
                command.arg("--in").arg(&output);
            }
            let saved = scratch
                .0
                .join(output.file_name().ok_or("missing output filename")?);
            command.arg("--save").arg(&saved).arg("--quiet");
            if results {
                command.arg("--results");
            }
            let done = command.output().map_err(|e| e.to_string())?;
            if !done.status.success() {
                let problem = String::from_utf8_lossy(&done.stderr);
                if !second {
                    if let Some(note) =
                        relations::drop_relations(&mut input, &mut kept, &problem, retries)
                    {
                        eprintln!("warning: {note}");
                        retries += 1;
                        scratch.clear_outputs()?;
                        continue;
                    }
                }
                return Err(format!(
                    "SolidCraft could not build the design: {}",
                    problem.trim()
                ));
            }
            let result = if results {
                let actual: Vec<Value> = serde_json::from_slice(&done.stdout)
                    .map_err(|e| format!("invalid SolidCraft results: {e}"))?;
                let mut restored = vec![Value::Null; kept.iter().max().map_or(0, |i| i + 1)];
                for (index, value) in kept.iter().zip(actual) {
                    restored[*index] = value;
                }
                Value::Array(restored)
            } else {
                Value::Null
            };
            scratch.publish(&output)?;
            return Ok(result);
        }
    };
    if supports_paths {
        let visibility = visibility.ok_or("missing visibility")?;
        let commands = input["commands"].as_array().ok_or("missing commands")?;
        let index = |key: &str| -> Result<usize, String> {
            visibility[key]
                .as_u64()
                .and_then(|n| usize::try_from(n).ok())
                .ok_or_else(|| format!("invalid visibility {key}"))
        };
        let start = index("fallback_start")?;
        let end = index("fallback_end")?;
        if start > end || end > commands.len() {
            return Err("invalid fallback range".into());
        }
        let build: Vec<_> = commands[..start]
            .iter()
            .chain(&commands[end..])
            .cloned()
            .collect();
        let write = |suffix: &str, value: Value| -> Result<PathBuf, String> {
            let path = output.with_file_name(format!("{suffix}.json"));
            std::fs::write(
                &path,
                serde_json::to_string_pretty(&value).map_err(|e| e.to_string())?,
            )
            .map_err(|e| e.to_string())?;
            Ok(path)
        };
        let build_path = write("build", json!({"commands":build}))?;
        let results = run(&build_path, false, true)?;
        let mut paths = Vec::new();
        for placement in visibility["placements"]
            .as_array()
            .ok_or("missing placements")?
        {
            let i = placement
                .as_u64()
                .and_then(|n| usize::try_from(n).ok())
                .ok_or("invalid placement")?;
            if i >= start {
                return Err("placement must precede fallback commands".into());
            }
            let occurrence = results[i]
                .get("occurrence")
                .filter(|v| !v.is_null())
                .ok_or("missing occurrence in build results")?;
            paths.push(json!([occurrence]));
        }
        let mut hides = visibility["body_hides"]
            .as_array()
            .ok_or("missing body hides")?
            .clone();
        hides
            .push(json!({"command":"browser.visibility","params":{"paths":paths,"visible":false}}));
        let hide_path = write("visibility", json!({"commands":hides}))?;
        run(&hide_path, true, false)?;
    } else {
        run(script, false, false)?;
    }
    Ok(())
}

fn open_docs() -> Result<(), String> {
    let status = if cfg!(target_os = "windows") {
        Command::new("cmd")
            .args(["/C", "start", "", HOMEPAGE])
            .status()
    } else if cfg!(target_os = "macos") {
        Command::new("open").arg(HOMEPAGE).status()
    } else {
        Command::new("xdg-open").arg(HOMEPAGE).status()
    };
    match status {
        Ok(s) if s.success() => Ok(()),
        Ok(s) => Err(format!("could not open {HOMEPAGE} ({s})")),
        Err(e) => Err(format!("could not open {HOMEPAGE}: {e}")),
    }
}

fn run() -> Result<ExitCode, String> {
    let cli = Cli::parse();
    match cli.command {
        Cmd::Info { json: as_json } => {
            if as_json {
                println!("{}", info());
            } else {
                let i = info();
                println!(
                    "{} {} ({})",
                    i["title"].as_str().unwrap_or(""),
                    i["version"].as_str().unwrap_or(""),
                    HOMEPAGE
                );
            }
            Ok(ExitCode::SUCCESS)
        }
        Cmd::InstallAddin {
            app_dir,
            json: as_json,
        } => {
            let result = install::install_addin(app_dir.as_deref());
            let report = match &result {
                Ok(path) => json!({"installed": true, "path": path.display().to_string()}),
                Err(reason) => json!({"installed": false, "reason": reason}),
            };
            if as_json {
                println!("{report}");
            } else {
                match result {
                    Ok(path) => println!("Installed the add-in to {}", path.display()),
                    Err(reason) => println!("Not installed: {reason}"),
                }
            }
            Ok(ExitCode::SUCCESS)
        }
        Cmd::OpenDocs => {
            open_docs()?;
            Ok(ExitCode::SUCCESS)
        }
        Cmd::Emit {
            model,
            output,
            solidcraft_cli,
        } => {
            run_emit(&model, &output, solidcraft_cli)?;
            Ok(ExitCode::SUCCESS)
        }
        Cmd::Build {
            script,
            output,
            solidcraft_cli,
        } => {
            run_build(&script, &output, solidcraft_cli)?;
            Ok(ExitCode::SUCCESS)
        }
        Cmd::Validate {
            model,
            script,
            solidcraft_cli,
        } => {
            let report = validate::run(&model, &script, solidcraft_cli.as_deref())?;
            println!(
                "{}",
                serde_json::to_string_pretty(&report.json).map_err(|e| e.to_string())?
            );
            Ok(if report.ok {
                ExitCode::SUCCESS
            } else {
                ExitCode::from(1)
            })
        }
    }
}

fn main() -> ExitCode {
    match run() {
        Ok(code) => code,
        Err(message) => {
            eprintln!("error: {message}");
            ExitCode::from(2)
        }
    }
}
