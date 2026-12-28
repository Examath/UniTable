using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

namespace UniTable
{
	//Format
	//Class Nbr	Section	Size	Available	Dates	Days	Time	Location
	//19009	PA01	370	335	4 Apr - 4 Apr	Tuesday	1pm - 3pm	MyUni, OL, Online Class

	/// <summary>
	/// Represents one of the timetabled classes that may be chosen when entering university
	/// </summary>
	public partial class UniClass : ObservableObject
	{
		/// <summary>
		/// Unique 5-digit class number
		/// </summary>
		public int Number { get; set; }

		/// <summary>
		/// Alphanumeric code for this class within the Subject
		/// </summary>
		public string Section { get; set; } = string.Empty;

		/// <summary>
		/// Number of seats in this class
		/// </summary>
		public int Size { get; set; }

		/// <summary>
		/// Number of seats available
		/// </summary>
		public int Available { get; set; }

		private string _Note = "";
		/// <summary>
		/// Gets or sets the note for this class
		/// </summary>
		public string Note
		{
			get => _Note;
			set => SetProperty(ref _Note, value);
		}

		/// <summary>
		/// List of sessions this class has
		/// </summary>
		public List<SessionEntry> SessionEntries { get; set; } = [];

		private bool _Selected = false;
		/// <summary>
		/// Gets or sets whether this class is chosen
		/// </summary>
		[XmlIgnore]
		public bool IsSelected
		{
			get => _Selected;
			internal set => SetProperty(ref _Selected, value);
		}

		/// <summary>
		/// Gets the sessions of selected classes that this class clashes with, in order of date
		/// </summary>
		/// <remarks>
		/// Set by <see cref="Model.VM.UpdateClashes"/>
		/// </remarks>
		[XmlIgnore]
		public List<Session> ClashingSessions { get; } = [];

		private string? _ClashInfo;
		/// <summary>
		/// Gets a description of the selected classes this class clashes with, or null if there are none
		/// </summary>
		/// <remarks>
		/// Set by <see cref="Model.VM.UpdateClashes"/>
		/// </remarks>
		[XmlIgnore]
		public string? ClashInfo
		{
			get => _ClashInfo;
			// HasClash depends on this, so the UI must be told to check it again as well
			internal set { if (SetProperty(ref _ClashInfo, value)) OnPropertyChanged(nameof(HasClash)); }
		}

		/// <summary>
		/// Gets whether this class clashes with any selected class
		/// </summary>
		public bool HasClash => ClashInfo != null;

		private int _SessionCount = 0;

		/// <summary>
		/// Gets the number of sessions associated with this class
		/// </summary>
		[XmlIgnore]
		public int SessionCount
		{
			get => _SessionCount;
			internal set => SetProperty(ref _SessionCount, value);
		}

		private bool _IsMouseOver = false;
		/// <summary>
		/// Gets or sets whether the user has their mosue over the UI for this class
		/// </summary>
		[XmlIgnore]
		public bool IsMouseOver
		{
			get => _IsMouseOver;
			set => SetProperty(ref _IsMouseOver, value);
		}

		public UniClass()
		{

		}

		/// <summary>
		/// Creates a university class entry from relavent data
		/// </summary>
		/// <param name="classNumber">Unique 5-digit class number</param>
		/// <param name="parts">
		///     Array of three strings in format
		///     <c>[Section, Size, Available]</c>
		/// </param>
		public UniClass(int classNumber, string[] parts)
		{
			Number = classNumber;
			Section = parts[0];
			Size = int.Parse(parts[1]);
			Available = (parts[2] == "FULL") ? 0 : int.Parse(parts[2]);
		}

		public override string ToString()
		{
			return $"{Section}";
		}

		/// <summary>
		/// Gets the number of seats taken out of the total size of the class
		/// </summary>
		public string Space
		{
			get => $"{Size - Available}/{Size}";
		}

		private string _Timings = "Not Computed";
		/// <summary>
		/// Gets the time and location the sessions of this class are held, if any
		/// </summary>
		[XmlIgnore]
		public string Timings
		{
			get => _Timings;
			private set => SetProperty(ref _Timings, value);
		}

		/// <summary>
		/// Calculates <see cref="Timings"/> by looping through all session entries
		/// </summary>
		internal void ComputeTimings()
		{
			if (SessionEntries.Count < 1)
			{
				Timings = "Empty";
			}
			else
			{
				Dictionary<string, int> TimingsL = [];
				Dictionary<string, int> LocationsL = [];
				List<(string Timing, string Location)> pairs = [];

				foreach (SessionEntry sessionEntry in SessionEntries)
				{
					string timing = $"{sessionEntry.DayOfWeek.ToString()[..2]} {sessionEntry.StartTime:HH}-{sessionEntry.EndTime:HH}";

					TimingsL[timing] = TimingsL.GetValueOrDefault(timing) + 1;
					LocationsL[sessionEntry.Location] = LocationsL.GetValueOrDefault(sessionEntry.Location) + 1;
					// Note each different combination of time and location
					if (!pairs.Contains((timing, sessionEntry.Location))) pairs.Add((timing, sessionEntry.Location));
				}

				IEnumerable<string> timings = TimingsL.OrderByDescending((d) => d.Value).Select(x => x.Key);
				IEnumerable<string> locations = LocationsL.OrderByDescending((d) => d.Value).Select(x => x.Key);
				IEnumerable<string> compactLocations = locations.Select(location => LocationCodeRegex().Replace(location, ""));

				if (TimingsL.Count > 1 && LocationsL.Count > 1 && pairs.Count == LocationsL.Count)
				{
					// Each location has only one time, so show them together
					IEnumerable<string> compactPairs = pairs.Select(p => $"{p.Timing} @ {LocationCodeRegex().Replace(p.Location, "")}");
					Timings = $"{string.Join(" | ", compactPairs)}    ({string.Join(" | ", pairs.Select(p => p.Location))})";
				}
				else if (TimingsL.Count > 1 && LocationsL.Count > 1) // Super Variant
				{
					Timings = $"Various times @ {string.Join(" | ", compactLocations)}    ({string.Join(" | ", locations)})";
				}
				else
				{
					Timings = $"{string.Join(", ", timings)} @ {string.Join(" | ", compactLocations)}    ({string.Join(" | ", locations)})";
				}
			}
		}

		[GeneratedRegex(@"[a-z]+ ?")]
		private static partial Regex LocationCodeRegex();
	}
}
