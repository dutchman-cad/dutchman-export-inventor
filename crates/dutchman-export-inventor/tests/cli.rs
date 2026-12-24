//! Runs the built program the way Dutchman does.

use serde_json::Value;
use std::path::PathBuf;
use std::process::Command;

const MODELS: [&str; 13] = [
    "box",
    "revolve",
    "box_fillet",
    "box_hole",
    "box_counterbore",
    "assembly_hole",
    "hole_counterbore_point",
    "hole_countersink_point",
    "hole_start_above_face",
    "hole_start_extended",
    "hole_axis_x",
    "hole_two_directions",
    "hole_tapped_length",
];

fn bin() -> Command {
    Command::new(env!("CARGO_BIN_EXE_dutchman-export-inventor"))
}

fn repo_root() -> PathBuf {
    PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../..")
}

#[test]
fn info_matches_the_module_contract() {
    let out = bin().args(["info", "--json"]).output().expect("run");
    assert!(out.status.success());
    let v: Value = serde_json::from_slice(&out.stdout).expect("json");
    assert_eq!(v["schema"], "dutchman.module-info/1");
    assert_eq!(v["name"], "export-inventor");
    assert_eq!(v["kind"], "cad-exporter");
    assert_eq!(v["interface"], 1);
    assert_eq!(v["version"], env!("CARGO_PKG_VERSION"));
    assert_eq!(v["app"], "inventor");
    assert_eq!(v["title"], "Inventor exporter");
    assert_eq!(v["author"], "Dutchman contributors");
    assert_eq!(
        v["homepage"],
        "https://github.com/dutchman-cad/dutchman-export-inventor"
    );
    assert_eq!(v["license"], "Apache-2.0");
}

#[test]
fn install_addin_copies_the_built_files_into_the_given_folder() {
    let src = tempfile::tempdir().expect("tempdir");
    std::fs::write(src.path().join("dutchman-export-inventor.dll"), b"dll").unwrap();
    std::fs::write(
        src.path().join("dutchman-export-inventor.addin"),
        "<Addin><Assembly>x.dll</Assembly></Addin>",
    )
    .unwrap();
    let dir = tempfile::tempdir().expect("tempdir");
    let out = bin()
        .env("DUTCHMAN_EXPORT_INVENTOR_ADDIN", src.path())
        .args(["install-addin", "--json", "--app-dir"])
        .arg(dir.path())
        .output()
        .expect("run");
    assert!(out.status.success());
    let v: Value = serde_json::from_slice(&out.stdout).expect("json");
    assert_eq!(v["installed"], true);
    assert!(dir.path().join("dutchman-export-inventor.dll").is_file());
    let manifest =
        std::fs::read_to_string(dir.path().join("dutchman-export-inventor.addin")).unwrap();
    assert!(manifest.contains(
        &dir.path()
            .join("dutchman-export-inventor.dll")
            .display()
            .to_string()
    ));
    assert_eq!(v["path"], dir.path().display().to_string());
}

#[test]
fn install_addin_says_why_when_the_files_are_missing() {
    let src = tempfile::tempdir().expect("tempdir");
    let dir = tempfile::tempdir().expect("tempdir");
    let out = bin()
        .env("DUTCHMAN_EXPORT_INVENTOR_ADDIN", src.path())
        .args(["install-addin", "--json", "--app-dir"])
        .arg(dir.path())
        .output()
        .expect("run");
    assert!(out.status.success());
    let v: Value = serde_json::from_slice(&out.stdout).expect("json");
    assert_eq!(v["installed"], false);
    assert!(v["reason"].as_str().is_some_and(|r| !r.is_empty()));
}

#[test]
fn emit_writes_a_script_for_every_model() {
    let dir = tempfile::tempdir().expect("tempdir");
    for name in MODELS {
        let model = repo_root().join(format!("tests/models/{name}.json"));
        let out_path = dir.path().join(format!("{name}.solidcraft.json"));
        let status = bin()
            .arg("emit")
            .arg(&model)
            .arg("-o")
            .arg(&out_path)
            .status()
            .expect("run");
        assert!(status.success(), "{name}");
        let v: Value =
            serde_json::from_str(&std::fs::read_to_string(&out_path).expect("read")).expect("json");
        assert!(
            v["commands"].as_array().is_some_and(|c| !c.is_empty()),
            "{name}"
        );
    }
}

/// A script names its stored shapes relative to its own folder, so each must be there.
#[test]
fn emit_saves_every_file_the_script_inserts() {
    let dir = tempfile::tempdir().expect("tempdir");
    let mut inserted = 0;
    for entry in std::fs::read_dir(repo_root().join("tests/models")).expect("folder") {
        let model = entry.expect("entry").path();
        if model.extension() != Some("json".as_ref()) {
            continue;
        }
        let name = model.file_stem().expect("name").to_string_lossy();
        let script = dir.path().join(format!("{name}.solidcraft.json"));
        let out = bin()
            .arg("emit")
            .arg(&model)
            .arg("-o")
            .arg(&script)
            .output();
        if !out.expect("run emit").status.success() {
            continue;
        }
        let v: Value =
            serde_json::from_str(&std::fs::read_to_string(&script).expect("read")).expect("json");
        for command in v["commands"].as_array().expect("commands") {
            if matches!(
                command["command"].as_str(),
                Some("file.insert_step" | "file.insert_mesh")
            ) {
                let path = command["params"]["path"].as_str().expect("path");
                assert!(dir.path().join(path).is_file(), "{name}: {path} is missing");
                inserted += 1;
            }
        }
    }
    assert!(inserted > 0, "no model has a stored shape");
}

/// Needs SolidCraft: set SOLIDCRAFT_CLI to a solidcraft-cli binary.
#[test]
fn emitted_scripts_validate_against_solidcraft() {
    let Ok(cli) = std::env::var("SOLIDCRAFT_CLI") else {
        eprintln!("SOLIDCRAFT_CLI is not set; skipping");
        return;
    };
    let dir = tempfile::tempdir().expect("tempdir");
    for name in MODELS {
        let model = repo_root().join(format!("tests/models/{name}.json"));
        let script = dir.path().join(format!("{name}.solidcraft.json"));
        let status = bin()
            .arg("emit")
            .arg(&model)
            .arg("-o")
            .arg(&script)
            .status()
            .expect("run emit");
        assert!(status.success(), "{name}: emit");
        let out = bin()
            .arg("validate")
            .arg(&model)
            .arg(&script)
            .arg("--solidcraft-cli")
            .arg(&cli)
            .output()
            .expect("run validate");
        assert!(
            out.status.success(),
            "{name}: validate failed:\n{}",
            String::from_utf8_lossy(&out.stdout)
        );
    }
}

#[test]
fn unsupported_source_values_do_not_change_emission() {
    let mut model: Value = serde_json::from_str(
        &std::fs::read_to_string(repo_root().join("tests/models/box.json")).expect("model"),
    )
    .expect("json");
    let refused = serde_json::json!({
        "id": "refused", "name": "Flange", "kind": "unsupported",
        "suppressed": false, "fusion_type": "FlangeFeature",
        "source_type": "FlangeFeature", "reason": "unverified attachment"
    });
    model["timeline"]
        .as_array_mut()
        .expect("timeline")
        .push(refused);
    let plain = solidcraft_emit::emit(&model).expect("plain");
    let values = serde_json::json!({
        "replayable": false, "height_mm": 12, "unread": ["angle_deg: unavailable"]
    });
    model["timeline"]
        .as_array_mut()
        .unwrap()
        .last_mut()
        .unwrap()["source_values"] = values;
    let observed = solidcraft_emit::emit(&model).expect("observed");
    assert_eq!(plain.script, observed.script);
    assert_eq!(plain.warnings, observed.warnings);
    assert_eq!(plain.infos, observed.infos);
}

#[test]
fn refused_cut_regions_and_sign_do_not_change_emission() {
    let mut model: Value = serde_json::from_str(
        &std::fs::read_to_string(repo_root().join("tests/models/box.json")).expect("model"),
    )
    .expect("json");
    let golden: Value = serde_json::from_str(
        &std::fs::read_to_string(repo_root().join("tests/golden/box.solidcraft.json"))
            .expect("golden"),
    )
    .expect("json");
    // A file written before the two values existed.
    model["timeline"]
        .as_array_mut()
        .expect("timeline")
        .push(serde_json::json!({
            "id": "refused", "name": "Cut1", "kind": "unsupported",
            "suppressed": false, "fusion_type": "CutFeature",
            "source_type": "CutFeature", "reason": "SheetCut_unmapped",
            "source_values": {
                "replayable": false, "profile_sketch": "t1",
                "direction": "kNegativeExtentDirection", "unread": []
            }
        }));
    let old = solidcraft_emit::emit(&model).expect("old file");
    assert_eq!(serde_json::to_value(&old.script).expect("script"), golden);
    let refused = model["timeline"]
        .as_array_mut()
        .unwrap()
        .last_mut()
        .unwrap();
    refused["source_values"]["profiles"] = serde_json::json!([
        {"point": [20, 30]}, {"loops": [{"outer": true, "curves": ["l1", "l2"]}]}
    ]);
    refused["source_values"]["normal_flipped"] = true.into();
    let new = solidcraft_emit::emit(&model).expect("new file");
    assert_eq!(old.script, new.script);
    assert_eq!(old.warnings, new.warnings);
    assert_eq!(old.infos, new.infos);
}

#[test]
fn a_contour_flange_thickness_side_does_not_change_emission() {
    for name in ["positive", "negative", "symmetric"] {
        let path = repo_root().join(format!("tests/models/sheet_contour_{name}.json"));
        let mut model: Value =
            serde_json::from_str(&std::fs::read_to_string(path).expect("model")).expect("json");
        let plain = solidcraft_emit::emit(&model).expect("plain");
        for values in [
            serde_json::json!({"thickness_side": "left", "unread": []}),
            serde_json::json!({"thickness_side": "right", "unread": []}),
            serde_json::json!({"unread": ["thickness_side: no faces"]}),
        ] {
            let contour = &mut model["timeline"][1];
            assert_eq!(contour["kind"], "sheet_contour");
            contour["source_values"] = values;
            let observed = solidcraft_emit::emit(&model).expect("observed");
            assert_eq!(plain.script.to_string(), observed.script.to_string());
            assert_eq!(plain.warnings, observed.warnings);
            assert_eq!(plain.infos, observed.infos);
        }
    }
}

#[test]
fn source_values_on_an_exported_loft_do_not_change_emission() {
    let mut model: Value = serde_json::from_str(
        &std::fs::read_to_string(repo_root().join("tests/models/loft.json")).expect("model"),
    )
    .expect("json");
    let plain = solidcraft_emit::emit(&model).expect("plain");
    let loft = model["timeline"]
        .as_array_mut()
        .expect("timeline")
        .iter_mut()
        .find(|item| item["kind"] == "loft")
        .expect("loft");
    loft["source_values"] = serde_json::json!({
        "replayable": false, "sections": [{"sketch": "t1"}, {}], "rails": [],
        "operation": "kJoinOperation", "closed": false,
        "unread": ["sections[1]: unavailable"]
    });
    let observed = solidcraft_emit::emit(&model).expect("observed");
    assert_eq!(plain.script, observed.script);
    assert_eq!(plain.warnings, observed.warnings);
    assert_eq!(plain.infos, observed.infos);
}

#[test]
fn the_direction_of_a_profile_does_not_change_emission() {
    for (name, kind) in [("box", "extrude"), ("emboss", "emboss")] {
        let path = repo_root().join(format!("tests/models/{name}.json"));
        let mut model: Value =
            serde_json::from_str(&std::fs::read_to_string(path).expect("model")).expect("json");
        let plain = solidcraft_emit::emit(&model).expect("plain");
        let item = model["timeline"]
            .as_array_mut()
            .expect("timeline")
            .iter_mut()
            .find(|item| item["kind"] == kind)
            .expect(kind);
        if kind == "emboss" {
            // Beside "parameters", with one list for each profile.
            item["reversed"] = serde_json::json!([["s1"]]);
        } else {
            let region = &mut item["profiles"][0]["loops"][0];
            assert!(region["curves"].is_array());
            region["reversed"] = serde_json::json!(["s1"]);
        }
        let observed = solidcraft_emit::emit(&model).expect("observed");
        assert_eq!(plain.script, observed.script, "{name}");
        assert_eq!(plain.warnings, observed.warnings, "{name}");
        assert_eq!(plain.infos, observed.infos, "{name}");
    }
}

#[test]
fn a_refused_loft_keeps_its_sketch_in_the_script() {
    let mut model: Value = serde_json::from_str(
        &std::fs::read_to_string(repo_root().join("tests/models/box.json")).expect("model"),
    )
    .expect("json");
    let plain = solidcraft_emit::emit(&model).expect("plain");
    let timeline = model["timeline"].as_array_mut().expect("timeline");
    let mut sketch = timeline
        .iter()
        .find(|item| item["kind"] == "sketch")
        .expect("sketch")
        .clone();
    sketch["id"] = "loft-section".into();
    sketch["name"] = "Loft section".into();
    timeline.push(sketch);
    timeline.push(serde_json::json!({
        "id": "refused", "name": "Refused loft", "kind": "unsupported",
        "suppressed": false, "fusion_type": "LoftFeature",
        "source_type": "LoftFeature", "reason": "unequal sections",
        "source_values": {"replayable": false, "sections": [{"sketch": "loft-section"}], "unread": []}
    }));
    let text = |script| serde_json::to_string(script).expect("script");
    let with_sketch = solidcraft_emit::emit(&model).expect("with sketch");
    assert!(!text(&plain.script).contains("Loft section"));
    assert!(text(&with_sketch.script).contains("Loft section"));
    assert!(!text(&with_sketch.script).contains("Refused loft"));
}

/// The neutral models in `tests/release`, shared with the Fusion exporter: assemblies whose
/// features once went into the wrong part. The rebuild check before each release reads the
/// same folder. Needs SolidCraft: set SOLIDCRAFT_CLI to a solidcraft-cli binary.
#[test]
fn release_exports_match_fusion_in_solidcraft() {
    let Ok(cli) = std::env::var("SOLIDCRAFT_CLI") else {
        eprintln!("SOLIDCRAFT_CLI is not set; skipping");
        return;
    };
    let dir = tempfile::tempdir().expect("tempdir");
    let mut checked = 0;
    for entry in std::fs::read_dir(repo_root().join("tests/release")).expect("folder") {
        let model = entry.expect("entry").path();
        let name = model.file_stem().expect("name").to_string_lossy();
        let script = dir.path().join(format!("{name}.solidcraft.json"));
        let status = bin()
            .arg("emit")
            .arg(&model)
            .arg("-o")
            .arg(&script)
            .status()
            .expect("run emit");
        assert!(status.success(), "{name}: emit");
        let out = bin()
            .arg("validate")
            .arg(&model)
            .arg(&script)
            .arg("--solidcraft-cli")
            .arg(&cli)
            .output()
            .expect("run validate");
        assert!(
            out.status.success(),
            "{name}: validate failed:\n{}",
            String::from_utf8_lossy(&out.stdout)
        );
        checked += 1;
    }
    assert!(checked >= 6, "only {checked} exports in tests/release");
}

/// A part with a refused step arrives as its finished shape: the script inserts it, and the
/// refused step stays in the report.
#[test]
fn emit_keeps_the_stored_shape_and_names_the_refused_step() {
    let dir = tempfile::tempdir().expect("tempdir");
    let text =
        std::fs::read_to_string(repo_root().join("tests/models/base_step.json")).expect("model");
    let mut model: Value = serde_json::from_str(&text).expect("json");
    let note = "Part.ipt/Loft1: LoftFeature: not supported yet; kept as stored geometry";
    model["warnings"] = serde_json::json!([note]);
    let source = dir.path().join("kept.model.json");
    std::fs::write(&source, model.to_string()).expect("write");
    let script = dir.path().join("kept.solidcraft.json");
    let out = bin()
        .arg("emit")
        .arg(&source)
        .arg("-o")
        .arg(&script)
        .output()
        .expect("run");
    assert!(out.status.success());
    assert!(String::from_utf8_lossy(&out.stderr).contains(note));
    let script = std::fs::read_to_string(&script).expect("script");
    assert!(script.contains("file.insert_step"));
}

/// Several stored solids arrive as one entry each, and each is compared with its own listed body.
#[test]
fn emit_inserts_every_stored_solid() {
    let dir = tempfile::tempdir().expect("tempdir");
    let text =
        std::fs::read_to_string(repo_root().join("tests/models/base_step.json")).expect("model");
    let mut model: Value = serde_json::from_str(&text).expect("json");
    let first = model["timeline"][0]["step_bodies"][0].clone();
    let payload = first["step_text"].as_str().expect("step");
    let mut second = first.clone();
    second["name"] = serde_json::json!("Seed (2)");
    second["step_text"] = serde_json::json!(payload.replace(
        "MANIFOLD_SOLID_BREP('Seed',",
        "MANIFOLD_SOLID_BREP('Seed (2)',"
    ));
    model["timeline"][0]["step_bodies"] = serde_json::json!([first, second]);
    let source = dir.path().join("two.model.json");
    std::fs::write(&source, model.to_string()).expect("write");
    let script = dir.path().join("two.solidcraft.json");
    let status = bin()
        .arg("emit")
        .arg(&source)
        .arg("-o")
        .arg(&script)
        .status()
        .expect("run");
    assert!(status.success());
    let script: Value =
        serde_json::from_str(&std::fs::read_to_string(&script).expect("script")).expect("json");
    let inserted = script["commands"]
        .as_array()
        .expect("commands")
        .iter()
        .filter(|command| command["command"] == "file.insert_step")
        .count();
    assert_eq!(inserted, 2);
}
