//! Takes the cosmetic threads that SolidCraft refuses out of a script.
//!
//! A cosmetic thread says which thread a cylinder has and never changes the shape. SolidCraft still
//! stops the whole script at one it doesn't take: a size it doesn't know, or a hole that isn't
//! drilled for the thread. So a script with threads is tried once more for each refused one, and
//! only the thread is left out, with a note.

use serde_json::{json, Value};
use std::path::Path;

/// Tries the script until SolidCraft takes every cosmetic thread left in it. `save` writes the
/// script where `cli` reads it. Gives what to say about the threads that were left out.
pub fn settle(
    script: &mut Value,
    cli: Option<&Path>,
    output: &Path,
    save: impl Fn(&Value) -> Result<(), String>,
) -> Result<Vec<String>, String> {
    let mut notes = Vec::new();
    while has_thread(script) {
        save(script)?;
        let tried = cli.and_then(|cli| {
            crate::in_script_folder(cli, output)
                .ok()?
                .arg("eval")
                .arg(crate::absolute(output).ok()?)
                .output()
                .ok()
        });
        let Some(done) = tried else {
            notes.extend(drop_untried(script));
            break;
        };
        if done.status.success() {
            break;
        }
        // Another step that fails is not a thread's fault: building the script reports it.
        let Some(note) = drop_refused(script, &String::from_utf8_lossy(&done.stderr)) else {
            break;
        };
        notes.push(note);
    }
    Ok(notes)
}

/// Whether a command only labels a cylinder with a cosmetic thread, which changes no shape.
fn is_label(command: &Value) -> bool {
    command["command"] == "solid.thread" && command["params"]["modeled"] == false
}

fn is_tapped(command: &Value) -> bool {
    command["command"] == "solid.hole" && command["params"]["thread"].is_string()
}

fn has_thread(script: &Value) -> bool {
    script["commands"].as_array().is_some_and(|commands| {
        commands
            .iter()
            .any(|command| is_label(command) || is_tapped(command))
    })
}

/// The size and class a command's cosmetic thread has.
fn size(command: &Value) -> Option<(Value, Value)> {
    let params = &command["params"];
    if is_label(command) {
        Some((params["designation"].clone(), params["class"].clone()))
    } else if is_tapped(command) {
        Some((params["thread"].clone(), params["thread_class"].clone()))
    } else {
        None
    }
}

/// The number of the step that stopped a script, from what `solidcraft-cli` printed, and why.
fn failed_step(stderr: &str) -> Option<(usize, &str)> {
    stderr.lines().find_map(|line| {
        let (_, rest) = line.split_once("step ")?;
        let (number, rest) = rest.split_once(" (")?;
        let (_, problem) = rest.split_once("): ")?;
        Some((number.parse().ok()?, problem))
    })
}

/// Leaves out the thread SolidCraft stopped at, or gives nothing when it stopped for another
/// reason. A size it doesn't know is left out wherever it is. A thread that doesn't fit is a fault
/// of that one cylinder.
fn drop_refused(script: &mut Value, stderr: &str) -> Option<String> {
    let (step, problem) = failed_step(stderr)?;
    let at = step.checked_sub(1)?;
    let failed = script["commands"].as_array()?.get(at)?;
    let wanted = size(failed)?;
    if is_tapped(failed)
        && !["thread", "tapped"]
            .iter()
            .any(|word| problem.contains(word))
    {
        return None;
    }
    let alone = ["fit", "face", "body", "Body", "end", "diameter", "drill"]
        .iter()
        .any(|word| problem.contains(word));
    let names = remove(script, |index, command| {
        index == at || (!alone && size(command).as_ref() == Some(&wanted))
    });
    Some(format!(
        "Info: {}: SolidCraft doesn't take the cosmetic thread {}, so it is left out; the diameter is Inventor's: {problem}",
        names.join(", "),
        wanted.0.as_str().unwrap_or("")
    ))
}

/// Without SolidCraft nobody has tried the threads, and a refused one would stop the script later.
fn drop_untried(script: &mut Value) -> Option<String> {
    let names = remove(script, |_, _| true);
    (!names.is_empty()).then(|| {
        format!(
            "Info: {}: the cosmetic thread is left out, because SolidCraft wasn't there to try it; the diameter is Inventor's",
            names.join(", ")
        )
    })
}

/// Takes the threads that `wanted` picks out of the script and gives the names of their steps. A
/// hole stays without its thread; a label goes as a whole, and the positions that the script keeps
/// of later commands move with it.
fn remove(script: &mut Value, mut wanted: impl FnMut(usize, &Value) -> bool) -> Vec<String> {
    let mut names = Vec::new();
    let mut gone = Vec::new();
    let Some(commands) = script["commands"].as_array_mut() else {
        return names;
    };
    for (index, command) in commands.iter_mut().enumerate() {
        if size(command).is_none() || !wanted(index, command) {
            continue;
        }
        let name = command["params"]["name"].as_str().unwrap_or("a thread");
        names.push(name.to_string());
        if is_label(command) {
            gone.push(index);
        } else if let Some(params) = command["params"].as_object_mut() {
            for key in ["thread", "thread_class", "thread_depth", "hand"] {
                params.remove(key);
            }
        }
    }
    for index in gone.iter().rev() {
        commands.remove(*index);
    }
    let moved = |position: &Value| {
        let old = position.as_u64()?;
        let before = gone.iter().filter(|index| (**index as u64) < old).count() as u64;
        Some(json!(old - before))
    };
    if let Some(visibility) = script.get_mut("occurrence_visibility") {
        for key in ["fallback_start", "fallback_end"] {
            if let Some(new) = moved(&visibility[key]) {
                visibility[key] = new;
            }
        }
        if let Some(placements) = visibility["placements"].as_array_mut() {
            for placement in placements {
                if let Some(new) = moved(placement) {
                    *placement = new;
                }
            }
        }
    }
    names
}

#[cfg(test)]
mod tests {
    use super::*;

    fn hole(name: &str, thread: &str) -> Value {
        json!({"command": "solid.hole", "params": {"name": name, "diameter": 5.0, "thread": thread,
            "thread_class": "6H", "thread_depth": 8.0, "hand": "left"}})
    }

    fn label(name: &str, size: &str, modeled: bool) -> Value {
        json!({"command": "solid.thread", "params": {"name": name, "designation": size,
            "class": "6g", "modeled": modeled}})
    }

    #[test]
    fn a_drill_that_does_not_fit_costs_only_its_own_hole_the_thread() {
        let mut script = json!({"commands": [hole("A", "M6x1"), hole("B", "M6x1")]});
        let note = drop_refused(
            &mut script,
            "error: step 1 (solid.hole): a M6x1 tapped hole takes a drill from 4.917 to 5.153 mm",
        )
        .unwrap();
        assert!(note.starts_with("Info: A: ") && note.contains("M6x1"), "{note}");
        let bare = json!({"command": "solid.hole", "params": {"name": "A", "diameter": 5.0}});
        assert_eq!(script, json!({"commands": [bare, hole("B", "M6x1")]}));
    }

    #[test]
    fn an_unknown_size_goes_everywhere_and_a_modeled_thread_stays() {
        let kept = [label("B", "M8x1.25", false), label("D", "M6x1", true)];
        let mut script = json!({"commands":
            [label("A", "M6x1", false), kept[0], label("C", "M6x1", false), kept[1]]});
        assert_eq!(
            drop_refused(&mut script, "error: step 4 (solid.thread): unknown thread"),
            None
        );
        let note =
            drop_refused(&mut script, "error: step 1 (solid.thread): unknown thread").unwrap();
        assert!(note.starts_with("Info: A, C: "), "{note}");
        assert_eq!(script, json!({"commands": kept}));
    }

    #[test]
    fn another_failure_keeps_every_thread() {
        let given = json!({"commands": [hole("A", "M6x1")]});
        for stderr in [
            "error: step 1 (solid.hole): no face at `position`",
            "error: step 9 (solid.hole): unknown thread",
            "cannot read the file",
        ] {
            let mut script = given.clone();
            assert_eq!(drop_refused(&mut script, stderr), None, "{stderr}");
            assert_eq!(script, given);
        }
    }

    #[test]
    fn positions_of_later_commands_move_with_a_removed_label() {
        let placed = json!({"command": "component.create", "params": {}});
        let mut script = json!({
            "commands": [placed, label("A", "M6x1", false), placed, placed],
            "occurrence_visibility": {"fallback_start": 3, "fallback_end": 4, "placements": [0, 2]}
        });
        assert!(drop_untried(&mut script).unwrap().starts_with("Info: A: "));
        assert_eq!(script["commands"].as_array().unwrap().len(), 3);
        assert_eq!(
            script["occurrence_visibility"],
            json!({"fallback_start": 2, "fallback_end": 3, "placements": [0, 1]})
        );
        assert_eq!(drop_untried(&mut script), None);
    }
}
