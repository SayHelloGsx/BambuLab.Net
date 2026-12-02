using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BambuLab.Sdk.Models;

namespace BambuLab.Sdk;

public interface IPrinter : IPrinterReader, IPrinterOperator
{
    event Func<PrintStatusEnum, GcodeStateEnum, Task>? OnPrintStatusChanged;
    event Func<PrinterStateSnapshot, Task>? OnStateChanged;
    event Func<bool, Task>? OnConnectionStateChanged;
    event Func<bool, Task>? OnPrinterOnlineStateChanged;
    event Func<IReadOnlyList<HmsErrorEntry>, Task>? OnHmsErrorsChanged;
}
