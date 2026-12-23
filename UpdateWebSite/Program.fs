open System
open System.IO
open System.Text
open FluentFTP
open Microsoft.Extensions.Configuration

let templateFilename = "D:\\GitRepos\\Sprdef2\\Sprdef2\\web\\index.html.template"
let outputFilename = "D:\\GitRepos\\Sprdef2\\Sprdef2\\web\\index.html"

let versionHistory = @"
<li><strong>1.9:</strong> Some minor bug fixes and a new Copy/Paste feature.</li>
<li><strong>1.8:</strong> New sprites can be initialized by pasting CBM Prg Studio assembler BYTE statements.</li>
<li><strong>1.7:</strong> A better undo buffer.</li>
<li><strong>1.6:</strong> A new flood fill tool, a new sprite picker, a recent file list and new keyboard shortcuts.</li>
<li><strong>1.5:</strong> A new rectangle tool and a new circle tool.</li>
<li><strong>1.4:</strong> Export to prg file for Commodore 64/128 and D64 image file.</li>
<li><strong>1.3:</strong> CBM Prg Studio export, a few minor bug fixes, a new line tool and undo/redo functionality.</li>
<li><strong>1.2:</strong> Free hand editing, better sprite preview options and fixed an export bug. Use right mouse button to delete a pixel.</li>
<li><strong>1.1:</strong> New keyboard shortcuts, and added animation view.</li>"

let constants = 
    [
        "{{CurrentVersion}}", "1.9"
        "{{VersionHistory}}", versionHistory
        "{{LastUpdated}}", "2026-12-23"
        "{{UpdateMonth}}", "December 2026"
        "{{FileSize}}", "1.643 MB"
        "{{CurrentYear}}", DateTime.Now.Year.ToString("0000")
    ] |> Map.ofList

[<EntryPoint>]
let main argv =
    printfn "Reading configuration."

    let config = 
        ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("secrets.json", optional = false, reloadOnChange = true)
            .Build()

    let ftpHost = config.["FtpSettings:Host"]
    let ftpUser = config.["FtpSettings:User"]
    let ftpPassword = config.["FtpSettings:Password"]
    let ftpRemotePath = config.["FtpSettings:RemotePath"]

    printfn "Loading template data."

    if File.Exists(templateFilename) then
        let originalText = File.ReadAllText(templateFilename)

        let uppdatedText = 
            constants 
            |> Map.fold (fun (textAcc: string) placeholder value -> 
                textAcc.Replace(placeholder, value)) originalText

        File.WriteAllText(outputFilename, uppdatedText, Encoding.UTF8)
        printfn "HTML is written to '%s'." outputFilename

        // Upload website
        use klient = new FtpClient(ftpHost, ftpUser, ftpPassword)
        klient.Connect()
        let ftpRemotePath = ftpRemotePath + Path.GetFileName(outputFilename)
        printfn "Uploading '%s' to '%s'..." outputFilename ftpRemotePath
        let uploadStatus = klient.UploadFile(outputFilename, ftpRemotePath, FtpRemoteExists.Overwrite)

        if uploadStatus = FtpStatus.Success then
            printfn "Upload successful."
        else
            printfn "Failed to upload the file. Status: %A" uploadStatus
    else
        printfn "Template filename '%s' not found." templateFilename

    0
