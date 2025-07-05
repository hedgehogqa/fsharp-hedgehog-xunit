[<AutoOpen>]
module internal Hedgehog.Xunit.Prelude

open System
open System.Runtime.ExceptionServices
open System.Threading.Tasks

module Option =
  let requireSome msg =
    function
    | Some x -> x
    | None   -> failwith msg

module Seq =

  // https://github.com/dotnet/fsharp/blob/b9942004e8ba19bf73862b69b2d71151a98975ba/src/FSharp.Core/seqcore.fs#L172-L174
  let inline private checkNonNull argName arg =
    if isNull arg then
      nullArg argName

  // https://github.com/dotnet/fsharp/blob/b9942004e8ba19bf73862b69b2d71151a98975ba/src/FSharp.Core/seq.fs#L1710-L1719
  let seqTryExactlyOne (source: seq<_>) =
    checkNonNull "source" source
    use e = source.GetEnumerator()

    if e.MoveNext() then
      let v = e.Current
      if e.MoveNext() then None else Some v
    else
      None

module internal Type =
  let getAllAttributes<'T> (t: Type) : 'T list =
    t
    |> Seq.unfold (fun ty -> if ty = null then None else Some(ty, ty.BaseType))
    |> Seq.choose (fun ty ->
        ty.GetCustomAttributes(false)
        |> Seq.tryFind (fun attr -> attr :? 'T)
        |> Option.map (fun attr -> attr :?> 'T))
    |> Seq.toList

module internal Result =
  let ofThrowableAsync (f: unit -> Task<'T>) : Task<Result<'T, ExceptionDispatchInfo>> =
    task {
      try
        let! r = f ()
        return Ok r
      with ex ->
        return Error (ExceptionDispatchInfo.Capture ex)
    }

module internal AsyncDisposable =

  let disposeAfter (f: #IAsyncDisposable -> Task<'T>) (resource: #IAsyncDisposable) : Task<'T> =
    task {
      let! result = Result.ofThrowableAsync (fun () -> f resource)
      do! resource.DisposeAsync()

      match result with
      | Ok r -> return r
      | Error edi ->
          edi.Throw()
          return Unchecked.defaultof<_> // unreachable, but required by the compiler
    }
