open System.Text.RegularExpressions
open System.Globalization

type Expr =
    | Integer of bigint
    | Boolean of bool
    | Variable of string
    | ListLiteral of Expr list
    | Lambda of string * Expr
    | Let of string * Expr * Expr
    | LetRec of string * string * Expr * Expr
    | If of Expr * Expr * Expr
    | Apply of Expr * Expr
    | Infix of string * Expr * Expr
    | Delay of Expr

type Token =
    { Text: string
      Offset: int }

exception SyntaxError of int * string

let private lexer =
    Regex(@"--[^\r\n]*|\s+|[A-Za-z_][A-Za-z_0-9]*|[0-9]+|->|\|>|::|==|<=|[+*/<>=(),\[\]-]|.", RegexOptions.Singleline)

let private identifier = Regex(@"^[A-Za-z_][A-Za-z_0-9]*$")
let private integer = Regex(@"^[0-9]+$")
let private symbol = Regex(@"^(->|\|>|::|==|<=|[+*/<>=(),\[\]-])$")
let private keywords = set [ "let"; "rec"; "in"; "fn"; "if"; "then"; "else"; "true"; "false"; "later" ]

let private tokenize (source: string) =
    [ for m in lexer.Matches(source) do
        let lexeme = m.Value
        if not (System.String.IsNullOrWhiteSpace lexeme || lexeme.StartsWith "--") then
            if not (identifier.IsMatch lexeme || integer.IsMatch lexeme || symbol.IsMatch lexeme) then
                raise (SyntaxError(m.Index, sprintf "unexpected character %A" lexeme))
            yield { Text = lexeme; Offset = m.Index }
      yield { Text = "<end>"; Offset = source.Length } ]

let private expect expected = function
    | token :: rest when token.Text = expected -> rest
    | token :: _ -> raise (SyntaxError(token.Offset, sprintf "expected '%s', found '%s'" expected token.Text))
    | [] -> failwith "missing end token"

let private name = function
    | token :: rest when identifier.IsMatch token.Text && not (Set.contains token.Text keywords) ->
        token.Text, rest
    | token :: _ -> raise (SyntaxError(token.Offset, "expected a variable name"))
    | [] -> failwith "missing end token"

let private precedence = function
    | "|>" -> Some (1, 2)
    | "==" | "<" | "<=" -> Some (2, 3)
    | "::" -> Some (3, 3)
    | "+" | "-" -> Some (4, 5)
    | "*" | "/" -> Some (5, 6)
    | _ -> None

let rec private expression minimum tokens =
    let left, rest = prefix tokens
    suffix minimum left rest

and private suffix minimum left tokens =
    match tokens with
    | { Text = "(" } :: rest when minimum <= 7 ->
        let argument, tail = expression 0 rest
        suffix minimum (Apply(left, argument)) (expect ")" tail)
    | token :: rest ->
        match precedence token.Text with
        | Some (binding, rightMinimum) when binding >= minimum ->
            let right, tail = expression rightMinimum rest
            suffix minimum (Infix(token.Text, left, right)) tail
        | _ -> left, tokens
    | [] -> left, tokens

and private prefix = function
    | { Text = "let" } :: { Text = "rec" } :: rest ->
        let functionName, tail = name rest
        let parameter, tail = name (expect "(" tail)
        let body, tail = expression 0 (expect "=" (expect ")" tail))
        let scope, tail = expression 0 (expect "in" tail)
        LetRec(functionName, parameter, body, scope), tail
    | { Text = "let" } :: rest ->
        let variable, tail = name rest
        let value, tail = expression 0 (expect "=" tail)
        let scope, tail = expression 0 (expect "in" tail)
        Let(variable, value, scope), tail
    | { Text = "fn" } :: rest ->
        let parameter, tail = name rest
        let body, tail = expression 0 (expect "->" tail)
        Lambda(parameter, body), tail
    | { Text = "if" } :: rest ->
        let condition, tail = expression 0 rest
        let yes, tail = expression 0 (expect "then" tail)
        let no, tail = expression 0 (expect "else" tail)
        If(condition, yes, no), tail
    | { Text = "later" } :: rest ->
        let body, tail = expression 0 (expect "(" rest)
        Delay body, expect ")" tail
    | { Text = "(" } :: rest ->
        let value, tail = expression 0 rest
        value, expect ")" tail
    | { Text = "[" } :: { Text = "]" } :: rest -> ListLiteral [], rest
    | { Text = "[" } :: rest -> listItems [] rest
    | { Text = "-" } :: rest ->
        let value, tail = expression 6 rest
        Infix("-", Integer 0I, value), tail
    | { Text = "true" } :: rest -> Boolean true, rest
    | { Text = "false" } :: rest -> Boolean false, rest
    | token :: rest when integer.IsMatch token.Text ->
        Integer (bigint.Parse(token.Text, CultureInfo.InvariantCulture)), rest
    | token :: rest when identifier.IsMatch token.Text && not (Set.contains token.Text keywords) ->
        Variable token.Text, rest
    | token :: _ -> raise (SyntaxError(token.Offset, sprintf "expected an expression, found '%s'" token.Text))
    | [] -> failwith "missing end token"

and private listItems reversed tokens =
    let item, rest = expression 0 tokens
    match rest with
    | { Text = "," } :: tail -> listItems (item :: reversed) tail
    | _ -> ListLiteral (List.rev (item :: reversed)), expect "]" rest

let parse source =
    let tree, rest = expression 0 (tokenize source)
    expect "<end>" rest |> ignore
    tree
