using System.Runtime.CompilerServices;

// Compiled into every Framework assembly: the JIT does not clear locals and stackalloc memory before use.
[module: SkipLocalsInit]
