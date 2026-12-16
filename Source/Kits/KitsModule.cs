using System.Runtime.CompilerServices;

// Compiled into every kit's assembly: the JIT does not clear locals and stackalloc memory before use.
[module: SkipLocalsInit]
