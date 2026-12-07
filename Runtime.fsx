open Syntax

type Value =
    | Number of bigint
    | Flag of bool
    | Items of Value list
    | Function of (Value -> Value)
    | Suspended of Lazy<Value>

exception RuntimeError of string

let private error message = raise (RuntimeError message)

let rec render = function
    | Number n -> string n
    | Flag true -> "true"
    | Flag false -> "false"
    | Items xs -> "[" + (xs |> List.map render |> String.concat ", ") + "]"
    | Function _ -> "<function>"
    | Suspended _ -> "<suspension>"

let private apply fn argument =
    match fn with
    | Function invoke -> invoke argument
    | _ -> error "only functions can be called"

let private asList = function
    | Items xs -> xs
    | _ -> error "expected a list"

let rec private equal left right =
    match left, right with
    | Function _, _ | _, Function _ | Suspended _, _ | _, Suspended _ ->
        error "equality is undefined for functions and suspensions"
    | Number a, Number b -> a = b
    | Flag a, Flag b -> a = b
    | Items a, Items b ->
        List.length a = List.length b && List.forall2 equal a b
    | _ -> false

let private infix op left right =
    match op, left, right with
    | "|>", value, fn -> apply fn value
    | "::", value, Items xs -> Items (value :: xs)
    | "::", _, _ -> error "right operand of '::' must be a list"
    | "==", a, b -> Flag (equal a b)
    | "+", Number a, Number b -> Number (a + b)
    | "-", Number a, Number b -> Number (a - b)
    | "*", Number a, Number b -> Number (a * b)
    | "/", Number _, Number b when b = 0I -> error "division by zero"
    | "/", Number a, Number b -> Number (a / b)
    | "<", Number a, Number b -> Flag (a < b)
    | "<=", Number a, Number b -> Flag (a <= b)
    | _ -> error (sprintf "'%s' expects two integers" op)

let rec private eval env = function
    | Integer n -> Number n
    | Boolean b -> Flag b
    | Variable name ->
        match Map.tryFind name env with
        | Some value -> value
        | None -> error (sprintf "unknown name '%s'" name)
    | ListLiteral expressions -> Items (List.map (eval env) expressions)
    | Lambda (parameter, body) ->
        Function (fun value -> eval (Map.add parameter value env) body)
    | Let (name, value, scope) ->
        eval (Map.add name (eval env value) env) scope
    | LetRec (name, parameter, body, scope) ->
        let rec invoke value =
            let local = env |> Map.add name (Function invoke) |> Map.add parameter value
            eval local body
        eval (Map.add name (Function invoke) env) scope
    | If (condition, yes, no) ->
        match eval env condition with
        | Flag true -> eval env yes
        | Flag false -> eval env no
        | _ -> error "the condition of 'if' must be a boolean"
    | Apply (fn, argument) -> apply (eval env fn) (eval env argument)
    | Infix (op, left, right) -> infix op (eval env left) (eval env right)
    | Delay body -> Suspended (lazy (eval env body))

let private library =
    Map.ofList [
        "force", Function (function
            | Suspended job -> job.Value
            | _ -> error "'force' expects a suspension")
        "empty", Function (asList >> List.isEmpty >> Flag)
        "head", Function (fun value ->
            match asList value with
            | head :: _ -> head
            | [] -> error "'head' expects a nonempty list")
        "tail", Function (fun value ->
            match asList value with
            | _ :: tail -> Items tail
            | [] -> error "'tail' expects a nonempty list")
        "map", Function (fun fn ->
            Function (asList >> List.map (apply fn) >> Items))
        "filter", Function (fun predicate ->
            let keep value =
                match apply predicate value with
                | Flag result -> result
                | _ -> error "'filter' expects a boolean predicate"
            Function (asList >> List.filter keep >> Items))
        "fold", Function (fun fn ->
            Function (fun seed ->
                Function (asList >> List.fold (fun acc item -> apply (apply fn acc) item) seed)))
    ]

let evaluate expression = eval library expression
