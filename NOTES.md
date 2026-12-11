# Slider and cylindrical joints

The existing adapter and shared emitter already map slider and cylindrical
joints with angular/linear bounds. Added a guard against dropping a conflicting
second origin in joint.as_built. Coaxial origins with axial separation remain
supported; opposed or laterally separated axes are refused by joint name.
Added synthetic C# axis cases and a Rust regression for Inventor axes and limits.
See docs/inventor-slider-cylindrical.md.

Unverified: available inv2016-members dumps contain no joint members.
AssemblyJoint.Definition, JointType, OriginOne/OriginTwo, HasAngularPositionLimits,
HasLinearPositionLimits, AngularPositionStartLimit/EndLimit.Value, and
LinearPositionStartLimit/EndLimit.Value were pre-existing reads and remain
unverified against real Inventor 2016 here. No new Inventor API members added.
The real three slider and two cylindrical cases must be replayed; no claim is
made that they now export. SolidCraft 0.61 command execution and angular/linear
limit channel semantics remain unverified on this machine.

No C# compiler or released SolidCraft executable is available on PATH.
C# compilation (LangVersion 5), synthetic runner, and Rust regression await CI.
