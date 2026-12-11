# Hidden bodies and occurrences

- Read SurfaceBody.Visible into neutral solid body records without filtering solids.
- Remove the hidden-occurrence refusal in the Inventor extractor and emitter.
  Keep placement traversal, geometry emission, and mass validation intact.
- Emit separate informational losses, printed as Info by the CLI, for hidden
  solids and occurrences exported visible. Carry referenced part notes into the
  assembly without treating them as geometry failures.
- Add synthetic tests for hidden occurrences, hidden parents, and hidden bodies
  in referenced parts; compare command scripts with their visible equivalents.

Unverified: SurfaceBody.Visible is an Inventor API property, but the supplied
reflection dumps do not include the SurfaceBody interface. Compilation against
Inventor 2016 interop and a real hidden-body/occurrence export require Windows
validation. No new occurrence API members are used. No target visibility command
is assumed; visible geometry with an Info note is the fallback.

Checks: cargo fmt --all, git diff --check, and the Oxford comma checker pass.
Rust regression tests and C# 5 compilation were not run on fleet; CI or a
Windows Inventor machine must validate them.
