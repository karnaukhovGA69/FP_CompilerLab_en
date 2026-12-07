# Sprig

Sprig is a small functional language implemented in F#. It combines left-to-right data pipelines with explicit, memoized suspensions. A list can hold an ordinary value and a suspended tail, so the same function calls and pipeline syntax work for finite list transformations and for inspecting a stream one node at a time.

## Run Sprig

Install the .NET SDK with F# Interactive. The project was tested with .NET SDK 10 and has no external package dependencies.

```sh
dotnet fsi sprig.fsx examples/factorial.spr
dotnet fsi sprig.fsx examples/pipeline.spr
dotnet fsi sprig.fsx examples/closures.spr
dotnet fsi sprig.fsx examples/stream.spr
dotnet fsi tests.fsx
```

| Example | What it shows | Output |
| --- | --- | --- |
| [Factorial](examples/factorial.spr) | A recursive function with a base case | `3628800` |
| [Pipeline](examples/pipeline.spr) | Filtering, mapping and reducing a list | `185` |
| [Closures](examples/closures.spr) | Lexical scope and a function that returns another function | `[16, 17, 18]` |
| [Stream](examples/stream.spr) | Taking a finite prefix of an infinite sequence | `[7, 8, 9, 10, 11]` |

## Language guide

A source file contains one expression. The runner prints its value. Line comments start with `--`.

```text
let rec factorial(n) =
    if n <= 1 then 1 else n * factorial(n - 1)
in factorial(10)
```

`let x = value in body` binds a name in the body. `fn x -> body` creates a unary function that captures its lexical environment. For multiple arguments, nest functions and calls, as in `(fn x -> fn y -> x + y)(2)(3)`. `let rec f(x) = body in scope` also binds `f` inside its own body.

The value types are arbitrary-precision integers, booleans, immutable lists, functions and suspensions. Lists can contain mixed types. `::` prepends an element. `==` compares integers, booleans and lists structurally. Integer division truncates toward zero. `if` evaluates its condition and then only the selected branch. Calls evaluate their arguments eagerly. Use `later(expr)` to capture an expression and its environment, and `force(suspension)` to evaluate it once and reuse the result.

```text
[40, 55, 80, 95]
|> filter(fn score -> 60 <= score)
|> map(fn score -> score + 5)
|> fold(fn total -> fn score -> total + score)(0)
```

`value |> fnValue` applies the function on the right to the value on the left. From tightest to loosest, the operators are calls, unary minus, `* /`, `+ -`, `::`, `== < <=`, and `|>`. Prepending groups right to left. Other binary operators group left to right.

| Library function | Result |
| --- | --- |
| `empty(xs)` | Whether the list is empty |
| `head(xs)`, `tail(xs)` | First element or remaining list. Both require a nonempty list. |
| `map(f)(xs)` | Results of applying `f` to each element |
| `filter(predicate)(xs)` | Elements for which the predicate returns `true` |
| `fold(step)(seed)(xs)` | Left fold using `step(accumulator)(element)` |
| `force(suspension)` | Memoized result of a suspension |

## Implemented features

- [x] Named variables with `let`
- [x] Recursion with `let rec`
- [x] Explicit lazy evaluation with `later` and `force`
- [x] First-class functions
- [x] Lexical closures
- [ ] File input and output library functions
- [x] Immutable lists and user-defined lazy streams
- [x] List library functions

## Implementation and expressiveness

[Syntax.fsx](Syntax.fsx) tokenizes source and parses it into a discriminated union using recursive descent and precedence climbing. [Runtime.fsx](Runtime.fsx) evaluates the tree with immutable maps for environments. Its closure representation captures the lexical environment, and F# lazy values cache suspended computations. [sprig.fsx](sprig.fsx) handles source file input, output and exit codes.

Sprig's lambda-calculus core consists of variables, lambda abstraction and application. With theoretically unbounded resources, it can also express a two-counter machine. A recursive function carries the instruction number and both nonnegative integer counters as curried arguments. Nested conditionals dispatch instructions by number. An increment changes the corresponding counter and recurs with the next instruction. A conditional decrement tests for zero, then recurs with the appropriate counter and instruction. A halt instruction returns a value. The actual interpreter is bounded by the host's available memory and stack.

## Project and AI use

Individual submission for the Functional Programming course by Gleb Karnaukhov.

The prompt supplied the assignment and the course repository and asked for an
implementation of the homework. Generative AI drafted the language design in
F# along with the parser and evaluator. It also helped write the examples,
documentation and tests. The 26 tests cover operator precedence, closures,
recursion, delayed evaluation and error handling. They also run all four
example programs.
