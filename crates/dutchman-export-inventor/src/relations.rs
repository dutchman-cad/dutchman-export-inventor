//! Optional sketch commands may be refused without changing the drawn curves.
use serde_json::Value;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicUsize, Ordering};

/// So many refused relations are left out one at a time. After that, each refusal takes all relations
/// of its part, and after twice as many, those of the whole design. Every step takes at least one
/// command out, so the build comes to an end.
const MAX_RETRIES: usize = 8;

fn holds_sketch(command: &Value) -> bool {
    command["command"].as_str().is_some_and(|id| {
        id.starts_with("sketch.constraint.")
            || id == "sketch.dimension"
            || id == "sketch.centerline"
    })
}

fn failed_step(stderr: &str) -> Option<usize> {
    stderr.lines().find_map(|line| {
        let (_, rest) = line.split_once("step ")?;
        let (number, rest) = rest.split_once(" (")?;
        rest.contains("): ").then(|| number.parse().ok()).flatten()
    })
}

/// Indices in `kept` refer to the original results array, including placement results.
/// Emitted command parameters use names, not command offsets; they must stay unchanged.
pub fn drop_relations(
    script: &mut Value,
    kept: &mut Vec<usize>,
    problem: &str,
    retries: usize,
) -> Option<String> {
    let problem = problem.trim();
    let at = failed_step(problem)?.checked_sub(1)?;
    let commands = script.get_mut("commands")?.as_array_mut()?;
    let refused = commands.get(at).filter(|c| holds_sketch(c))?;
    let what = refused["command"]
        .as_str()?
        .trim_start_matches("sketch.")
        .replace("constraint.", "")
        .replace('_', " ");
    let start = commands[..at]
        .iter()
        .rposition(|c| c["command"] == "sketch.create")?;
    let sketch = commands[start]["params"]["name"]
        .as_str()
        .unwrap_or("a sketch")
        .to_owned();
    if retries < MAX_RETRIES {
        commands.remove(at);
        kept.remove(at);
        return Some(format!("sketch {sketch}: SolidCraft refused the {what}, so it is left out. The curves stay where they are: {problem}"));
    }
    let whole = retries >= 2 * MAX_RETRIES;
    // Component activation bounds the part whose sketch relations may be removed.
    let mut first = commands[..start]
        .iter()
        .rposition(|c| {
            matches!(
                c["command"].as_str(),
                Some("component.activate" | "component.create")
            )
        })
        .unwrap_or(0);
    let mut last = commands[at..]
        .iter()
        .position(|c| {
            matches!(
                c["command"].as_str(),
                Some("component.activate" | "component.create")
            )
        })
        .map_or(commands.len(), |n| at + n);
    if whole {
        (first, last) = (0, commands.len());
    }
    let mut count = 0;
    for i in (first..last).rev() {
        if holds_sketch(&commands[i]) {
            commands.remove(i);
            kept.remove(i);
            count += 1;
        }
    }
    let whose = if whole { "design" } else { "part" };
    Some(format!("sketch {sketch}: SolidCraft refused the {what}; the retry limit was reached, so the last {count} constraints and dimensions of the {whose}'s sketches are left out, and the curves stay where they are: {problem}"))
}

/// Every attempt owns a fresh folder. Failed saved designs and their sidecars are discarded together.
pub struct Scratch(pub PathBuf);
impl Scratch {
    /// A new folder beside `file`.
    pub fn new(file: &Path) -> Result<Self, String> {
        static NEXT: AtomicUsize = AtomicUsize::new(0);
        let parent = file
            .parent()
            .filter(|p| !p.as_os_str().is_empty())
            .unwrap_or(Path::new("."));
        let path = parent.join(format!(
            ".build-{}-{}",
            std::process::id(),
            NEXT.fetch_add(1, Ordering::Relaxed)
        ));
        std::fs::create_dir(&path).map_err(|e| e.to_string())?;
        Ok(Self(path))
    }
    pub fn clear_outputs(&self) -> Result<(), String> {
        for entry in std::fs::read_dir(&self.0).map_err(|e| e.to_string())? {
            let path = entry.map_err(|e| e.to_string())?.path();
            if path.is_dir() {
                std::fs::remove_dir_all(path)
            } else {
                std::fs::remove_file(path)
            }
            .map_err(|e| e.to_string())?;
        }
        Ok(())
    }
    pub fn publish(&self, output: &Path) -> Result<(), String> {
        let parent = output.parent().ok_or("missing output folder")?;
        let name = output.file_name().ok_or("missing output filename")?;
        if !self.0.join(name).is_file() {
            return Err("the build did not save a design".into());
        }
        for entry in std::fs::read_dir(&self.0).map_err(|e| e.to_string())? {
            let entry = entry.map_err(|e| e.to_string())?;
            if matches!(
                entry.file_name().to_str(),
                Some("commands.json" | "build.json" | "visibility.json")
            ) {
                continue;
            }
            let target = parent.join(entry.file_name());
            // Never clear a folder away: it can hold other files of the user.
            if target.is_dir() {
                return Err(format!("a folder is in the way: {}", target.display()));
            }
            if target.exists() {
                std::fs::remove_file(&target).map_err(|e| e.to_string())?;
            }
            std::fs::rename(entry.path(), target).map_err(|e| e.to_string())?;
        }
        Ok(())
    }
}
impl Drop for Scratch {
    fn drop(&mut self) {
        let _ = std::fs::remove_dir_all(&self.0);
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;
    fn script() -> (Value, Vec<usize>) {
        (
            json!({"commands":[
                {"command":"sketch.create","params":{"name":"Outline"}},
                {"command":"sketch.line"},
                {"command":"sketch.constraint.horizontal"},
                {"command":"sketch.dimension","params":{"name":"Width"}},
                {"command":"sketch.centerline"},
                {"command":"sketch.finish"},
                {"command":"solid.extrude","params":{"distance":"Width"}}
            ]}),
            (0..7).collect(),
        )
    }
    #[test]
    fn refused_constraint_in_middle() {
        let (mut s, mut kept) = script();
        let note = drop_relations(
            &mut s,
            &mut kept,
            "error: step 3 (sketch.constraint.horizontal): no",
            0,
        )
        .unwrap();
        assert!(note.contains("sketch Outline"));
        assert!(note.contains("horizontal"));
        assert_eq!(kept, [0, 1, 3, 4, 5, 6]);
    }
    #[test]
    fn two_refusals_remove_exactly_two_commands() {
        let (mut s, mut kept) = script();
        for round in 0..2 {
            assert!(
                drop_relations(&mut s, &mut kept, "error: step 3 (relation): no", round).is_some()
            );
        }
        assert_eq!(kept, [0, 1, 4, 5, 6]);
    }
    #[test]
    fn dimension_names_do_not_turn_into_command_offsets() {
        let (mut s, mut kept) = script();
        drop_relations(&mut s, &mut kept, "error: step 4 (sketch.dimension): no", 0).unwrap();
        assert_eq!(s["commands"][5]["params"]["distance"], "Width");
        assert_eq!(kept[5], 6);
    }
    #[test]
    fn limit_removes_remaining_relations() {
        let (mut s, mut kept) = script();
        let note = drop_relations(
            &mut s,
            &mut kept,
            "error: step 3 (relation): no",
            MAX_RETRIES,
        )
        .unwrap();
        assert!(note.contains("retry limit"));
        assert_eq!(kept, [0, 1, 5, 6]);
        // Nothing is left to take out, so the same refusal ends the build.
        assert!(drop_relations(
            &mut s,
            &mut kept,
            "error: step 3 (relation): no",
            MAX_RETRIES + 1
        )
        .is_none());
    }

    #[test]
    fn a_refusal_in_another_part_after_the_limit_takes_that_parts_relations() {
        let (mut s, mut kept) = script();
        let commands = s["commands"].as_array_mut().unwrap();
        commands.insert(
            0,
            json!({"command":"component.create", "params":{"name":"Other"}}),
        );
        kept.push(7);
        let refused = "error: step 4 (relation): no";
        assert!(drop_relations(&mut s, &mut kept, refused, MAX_RETRIES + 3).is_some());
        assert_eq!(kept, [0, 1, 2, 6, 7]);
    }

    #[test]
    fn after_twice_the_limit_the_whole_design_loses_its_relations() {
        let (mut s, _) = script();
        let commands = s["commands"].as_array_mut().unwrap();
        commands.push(json!({"command":"component.create", "params":{"name":"Other"}}));
        commands.push(json!({"command":"sketch.create", "params":{"name":"Other outline"}}));
        commands.push(json!({"command":"sketch.constraint.vertical"}));
        let mut kept: Vec<usize> = (0..commands.len()).collect();
        let refused = "error: step 3 (relation): no";
        let note = drop_relations(&mut s, &mut kept, refused, 2 * MAX_RETRIES).unwrap();
        assert!(note.contains("the design's sketches"));
        assert_eq!(kept, [0, 1, 5, 6, 7, 8]);
    }

    #[test]
    fn a_folder_with_the_name_of_the_design_is_left_alone() {
        let base = std::env::temp_dir().join(format!("relations-{}", std::process::id()));
        let output = base.join("part.sc");
        std::fs::create_dir_all(&output).unwrap();
        let scratch = Scratch::new(&output).unwrap();
        std::fs::write(scratch.0.join("part.sc"), "new").unwrap();
        assert!(scratch.publish(&output).unwrap_err().contains("in the way"));
        assert!(output.is_dir());
        drop(scratch);
        std::fs::remove_dir_all(&base).unwrap();
    }

    #[test]
    fn limit_keeps_other_parts_relations() {
        let (mut s, _) = script();
        let commands = s["commands"].as_array_mut().unwrap();
        commands.push(json!({"command":"component.create", "params":{"name":"Other"}}));
        commands.push(json!({"command":"sketch.create", "params":{"name":"Other outline"}}));
        commands.push(json!({"command":"sketch.constraint.vertical"}));
        let mut kept = (0..commands.len()).collect();
        drop_relations(
            &mut s,
            &mut kept,
            "error: step 3 (relation): no",
            MAX_RETRIES,
        )
        .unwrap();
        assert_eq!(s["commands"][6]["command"], "sketch.constraint.vertical");
    }

    #[test]
    fn solid_refusal_is_unchanged() {
        let (mut s, mut kept) = script();
        let before = s.clone();
        assert!(
            drop_relations(&mut s, &mut kept, "error: step 7 (solid.extrude): no", 0).is_none()
        );
        assert_eq!(s, before);
    }
}
