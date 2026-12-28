using Examath.Core.Model;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace UniTable.Model
{
	public partial class VM : XMLFileObject<TimetablePlanner>
	{
		public VM() : base(new FileFilter("UniTable TimetablePlanner Planner", "*.uttp"), new FileFilter("Old format", "*.cuacv"))
		{

		}

		public override void CreateFile()
		{
			Data = new();
		}

		#region Loading

		/// <summary>
		/// Determines the type of file, and runs an importer for .cuacv, or
		/// deserializes XML data from the file at <see cref="FileLocation"/> to <see cref="Data"/> asynchronously.
		/// </summary>
		public override async Task LoadFileAsync()
		{
			if (FileLocation != null)
			{
				if (Path.GetExtension(FileLocation) == ".cuacv")
				{
					TimetablePlanner timetablePlanner = new();
					await timetablePlanner.LoadCuacv(FileLocation);
					FileLocation = null;
					Data = timetablePlanner;
				}
				else
				{
					await base.LoadFileAsync();
				}
			}
		}
		public override void InitialiseData()
		{
			Data?.Initialize();
			UpdateBuckets();
			ComputeStatistics();
		}

		#endregion

		#region Buckets

		/// <summary>
		/// Gets the date of the earliest session
		/// </summary>
		public DateTime SessionsStartDate { get; private set; } = DateTime.MaxValue;

		/// <summary>
		/// Gets the date of the latest session
		/// </summary>
		public DateTime SessionsEndDate { get; private set; } = DateTime.MinValue;

		/// <summary>
		/// Gets or sets a list of weeks containing all sessions
		/// </summary>
		public WeekBucket[] Buckets { get; set; }

		/// <summary>
		/// Updates the bucketing of the sessions (performance intensive)
		/// </summary>
		public void UpdateBuckets()
		{
			if (Data == null) return;

			// Reset Bounds
			SessionsStartDate = DateTime.MaxValue;
			SessionsEndDate = DateTime.MinValue;

			// Generation Loop
			List<Session> sessions = [];
			List<string> campuses = [];

			foreach (CourseHeader courseHeader in Data.CourseHeaderList)
			{
				foreach (ClassType classType in courseHeader.ClassTypes)
				{
					foreach (UniClass uniClass in classType.Classes)
					{
						int sessionCount = 0;
						foreach (SessionEntry sessionEntry in uniClass.SessionEntries)
						{
							TimeSpan duration = sessionEntry.EndTime - sessionEntry.StartTime;
							bool isOnline = sessionEntry.Location.Contains("Online");

							// The campus is the last part of the location. Number each in the order it first appears
							int campusIndex = -1;
							if (!isOnline)
							{
								string campus = sessionEntry.Location.Split(", ")[^1];
								if (!campus.Contains("Campus")) campus = string.Empty;

								campusIndex = campuses.IndexOf(campus);
								if (campusIndex < 0)
								{
									campusIndex = campuses.Count;
									campuses.Add(campus);
								}
							}

							// Bounds
							if (sessionEntry.StartDate < SessionsStartDate) SessionsStartDate = sessionEntry.StartDate;
							if (sessionEntry.EndDate > SessionsEndDate) SessionsEndDate = sessionEntry.EndDate;

							// Generate
							for (DateTime i = sessionEntry.StartDate; i <= sessionEntry.EndDate; i = i.AddDays(7))
							{
								Session session = new(
									i + sessionEntry.StartTime.ToTimeSpan(),
									duration,
									sessionEntry.Location,
									campusIndex,
									isOnline,
									courseHeader,
									classType,
									uniClass
									);
								sessions.Add(session);
								sessionCount++;
							}
						}

						uniClass.SessionCount = sessionCount;
					}
				}
			}

			// Check if any exist
			if (sessions.Count < 1) return;

			// Prepare Bounds
			SessionsStartDate = SessionsStartDate.AddDays(-(double)SessionsStartDate.DayOfWeek);
			int NumberOfWeeks = (int)Math.Ceiling((SessionsEndDate - SessionsStartDate).TotalDays / 7) + 1;

			// Initialize each bucket

			Buckets = new WeekBucket[NumberOfWeeks];
			for (int i = 0; i < NumberOfWeeks; i++)
			{
				Buckets[i] = (new(SessionsStartDate.AddDays(i * 7), campuses));
			}

			// Add each session to respective bucket

			foreach (Session session in sessions)
			{
				// Positioning & more
				int weekIndex = (int)Math.Floor((session.StartTime - SessionsStartDate).TotalDays / 7);
				//session.WeekIndex = weekIndex;
				Buckets[weekIndex].Sessions.Add(session);
			}

			UpdateVisibleSessions();
			OnPropertyChanged(nameof(Buckets));
			//UpdateSelected();
		}

		/// <summary>
		/// Calls <see cref="WeekBucket.UpdateVisibleSessions"/> on each weekbucket in <see cref="Buckets"/>.
		/// This is much faster than <see cref="UpdateBuckets"/>, as the timetable does not need to be drawn again
		/// </summary>
		private void UpdateVisibleSessions()
		{
			if (Buckets == null) return;
			foreach (WeekBucket weekBucket in Buckets) weekBucket.UpdateVisibleSessions();
		}

		/// <summary>
		/// Calls <see cref="WeekBucket.ComputeStatistics"/> on each
		/// weekbucket in <see cref="Buckets"/>, then updates clashes
		/// </summary>
		public void ComputeStatistics()
		{
			if (Data == null || Buckets == null) return;
			(double, double) sum = (0.0, 0);
			foreach (WeekBucket weekBucket in Buckets)
			{
				(double, double) result = weekBucket.ComputeStatistics();
				sum = (sum.Item1 + result.Item1, sum.Item2 + result.Item2);
			}
			Data.Stats = $" : Total Classtime: {sum.Item1:#0.#}h | Total Commitment: {sum.Item2:#0.#}h";
			UpdateClashes();
		}

		/// <summary>
		/// Updates <see cref="UniClass.ClashingSessions"/> and <see cref="UniClass.ClashInfo"/> for every class, by checking it against the selected classes
		/// </summary>
		/// <remarks>
		/// The selected class of the same <see cref="ClassType"/> is not checked, as only one of them can be chosen.
		/// This requires the sessions to be sorted, which <see cref="WeekBucket.UpdateVisibleSessions"/> does.
		/// <para>Generated by Claude Opus 5.6, 2026-12-28</para>
		/// </remarks>
		private void UpdateClashes()
		{
			if (Data == null || Buckets == null) return;

			// Forget the previous clashes, including those of hidden courses
			List<UniClass> classes = [.. Data.CourseHeaderList.SelectMany(c => c.ClassTypes).SelectMany(t => t.Classes)];
			foreach (UniClass uniClass in classes) uniClass.ClashingSessions.Clear();

			// Go through the timetable week by week, comparing each session with the ones after it
			foreach (WeekBucket weekBucket in Buckets)
			{
				List<Session> sessions = weekBucket.VisibleSessions;
				for (int i = 0; i < sessions.Count; i++)
				{
					// Only sessions that start before this one ends can overlap
					for (int j = i + 1; j < sessions.Count && sessions[j].StartTime < sessions[i].EndTime; j++)
					{
						Session a = sessions[i], b = sessions[j];

						// Classes of the same type are alternatives, so they can't clash
						if (a.ClassType == b.ClassType) continue;

						// Only selected classes can get in the way. If both are selected, both are marked
						if (b.UniClass.IsSelected) a.UniClass.ClashingSessions.Add(b);
						if (a.UniClass.IsSelected) b.UniClass.ClashingSessions.Add(a);
					}
				}
			}

			// Write the tooltip of each class, with one line for each selected class it clashes with
			foreach (UniClass uniClass in classes)
			{
				IEnumerable<string> lines = uniClass.ClashingSessions.GroupBy(s => s.UniClass).Select(g =>
				{
					Session first = g.First();
					return $"{first.CourseHeader.Code} {first.CourseHeader.Number} {first.UniClass.Section} ({first.ClassType}): " +
						$"{g.Count()}x, first on {first.StartTime:ddd d MMM, H:mm} - {first.EndTime:H:mm}";
				});

				// Null removes the highlight
				uniClass.ClashInfo = uniClass.ClashingSessions.Count > 0
					? $"Warning - Clashes with:\n{string.Join("\n", lines)}"
					: null;
			}
		}

		protected override void Data_PropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			base.Data_PropertyChanged(sender, e);
			if (e.PropertyName == nameof(CourseHeader.ClassTypes))
			{
				UpdateBuckets();
				Data?.SetSelectedFromQuery(Data.Selection);
			}
			else if (e.PropertyName == nameof(CourseHeader.IsEnabled))
			{
				UpdateVisibleSessions();
			}

			// Check that stat property update does not trigger recursion.
			// Selection is only text, and any change to the classes themselves raises its own event
			if (e.PropertyName is not (nameof(TimetablePlanner.Stats) or nameof(TimetablePlanner.Selection)))
			{
				ComputeStatistics();
			}
		}

		#endregion
	}
}
