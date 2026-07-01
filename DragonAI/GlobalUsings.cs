// Using impliciti a livello di progetto, condivisi da ogni file di DragonAI.
global using System;
global using System.Collections.Generic;
global using System.Collections.Concurrent;
global using System.Collections.ObjectModel;
global using System.Linq;
global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Threading;
global using System.Threading.Tasks;
global using System.IO;
global using System.Diagnostics;
global using System.Net.Http;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Media.Imaging;
global using System.Windows.Input;
global using System.Windows.Threading;
global using Microsoft.Extensions.DependencyInjection;
global using DragonAI;
global using DragonAI.Core;
global using DragonAI.Services;
global using DragonAI.Models;
global using DragonAI.Helpers;
global using DragonAI.UI;
global using DragonAI.UI.Windows;
global using DragonAI.Converters;

// Il cervello (Brain/) e le sue regioni cognitive — vedi DragonAI/ARCHITECTURE.md.
// Brain.Unified è il Cervello Cognitivo Unificato: l'unico centro decisionale
// dell'ecosistema, di cui DragonOrchestrator è il sistema nervoso.
global using DragonAI.Brain;
global using DragonAI.Brain.Unified;
global using DragonAI.Brain.Antigravity;
global using DragonAI.Brain.Obsidian;
global using DragonAI.Brain.Nexo;
global using DragonAI.Brain.Nexo.Learning;
global using DragonAI.Brain.Executive;
global using DragonAI.Brain.Perception;
global using DragonAI.Brain.Perception.Realtime;
global using DragonAI.Brain.Perception.Vision;
global using DragonAI.Brain.Limbic;
global using DragonAI.Brain.Metacognition;
global using DragonAI.Brain.Metacognition.Verification;
global using DragonAI.Brain.Autonomic;
global using DragonAI.Brain.Neural;
