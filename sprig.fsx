#load "Syntax.fsx"
#load "Runtime.fsx"

open System
open System.IO

let run path =
    try
        let source = File.ReadAllText path
        try
            source |> Syntax.parse |> Runtime.evaluate |> Runtime.render |> printfn "%s"
            0
        with
        | Syntax.SyntaxError (offset, message) ->
            let preceding = source.Substring(0, offset)
            let line = 1 + (preceding |> Seq.filter ((=) '\n') |> Seq.length)
            let column = offset - preceding.LastIndexOf '\n'
            eprintfn "%s:%d:%d: syntax error: %s" path line column message
            1
        | Runtime.RuntimeError message ->
            eprintfn "%s: runtime error: %s" path message
            1
    with
    | :? IOException as error ->
        eprintfn "%s" error.Message
        1
    | :? UnauthorizedAccessException as error ->
        eprintfn "%s" error.Message
        1

match fsi.CommandLineArgs |> Array.skip 1 with
| [| path |] -> exit (run path)
| _ ->
    eprintfn "Usage: dotnet fsi sprig.fsx path/to/program.spr"
    exit 2
