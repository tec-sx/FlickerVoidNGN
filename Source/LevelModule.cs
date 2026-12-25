using System.Runtime.CompilerServices;

// Compiled into every assembly of the four levels: the JIT does not clear locals and stackalloc memory before use.
[module: SkipLocalsInit]
