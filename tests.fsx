#load "Syntax.fsx"
#load "Runtime.fsx"

open System.IO

let run source =
    source |> Syntax.parse |> Runtime.evaluate |> Runtime.render

let check label expected actual =
    if actual <> expected then
        failwithf "%s: expected %A, got %A" label expected actual

let cases = [
    "precedence", "2 + 3 * 4 - 1", "13"
    "associativity", "12 / 3 / 2", "2"
    "negative integer", "-2 * 3", "-6"
    "list construction", "1 :: 2 :: []", "[1, 2]"
    "list equality", "[[1], true] == [[1], true]", "true"
    "big integers", "999999999999999999999 + 1", "1000000000000000000000"
    "zero factorial", "let rec f(n) = if n == 0 then 1 else n * f(n - 1) in f(0)", "1"
    "condition chooses one branch", "if false then 1 / 0 else 42", "42"
    "suspension stays unevaluated", "let x = later(1 / 0) in 42", "42"
    "suspension captures scope", "let x = 2 in let s = later(x) in let x = 3 in force(s)", "2"
    "recursion captures scope", "let base = 7 in let rec f(n) = if n == 0 then base else f(n - 1) in let base = 9 in f(2)", "7"
    "empty fold", "[] |> fold(fn a -> fn b -> a + b)(5)", "5"
]

for label, source, expected in cases do
    check label expected (run source)

let examples = [
    "factorial.spr", "3628800"
    "closures.spr", "[16, 17, 18]"
    "pipeline.spr", "185"
    "stream.spr", "[7, 8, 9, 10, 11]"
]

for file, expected in examples do
    let path = Path.Combine(__SOURCE_DIRECTORY__, "examples", file)
    check file expected (File.ReadAllText path |> run)

let runtimeErrors = [
    "x", "unknown name 'x'"
    "force(later(1 / 0))", "division by zero"
    "if 1 then 2 else 3", "the condition of 'if' must be a boolean"
    "head([])", "'head' expects a nonempty list"
    "1 :: 2", "right operand of '::' must be a list"
    "[1] |> filter(fn x -> x)", "'filter' expects a boolean predicate"
]

for source, expected in runtimeErrors do
    try
        run source |> ignore
        failwithf "expected a runtime error for %s" source
    with Runtime.RuntimeError message -> check source expected message

let syntaxErrors = [ "let x = 1", 9; "1 @ 2", 2; "[1,]", 3; "1 2", 2 ]

for source, expected in syntaxErrors do
    try
        Syntax.parse source |> ignore
        failwithf "expected a syntax error for %s" source
    with Syntax.SyntaxError (offset, _) -> check source expected offset

printfn "Passed %d tests" (cases.Length + examples.Length + runtimeErrors.Length + syntaxErrors.Length)
