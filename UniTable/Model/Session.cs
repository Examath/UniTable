using System;
using System.ComponentModel;

namespace UniTable
{
	/// <summary>
	/// Represents the date, time, duration and location of a single session in university
	/// </summary>
	public class Session : IComparable<Session>, INotifyPropertyChanged
	{
		/// <summary>
		/// Gets the default scale for offsets
		/// </summary>
		public static double PixelsPerHour { get; set; } = 10;

		/// <summary>
		/// Gets the numbers of displayed hours per day
		/// </summary>
		public static readonly double HoursPerDay = 12;

		/// <summary>
		/// Gets the day first displayed
		/// </summary>
		/// <remarks>
		/// Sunday is 0, Monday is 1, and so on
		/// </remarks>
		public static readonly double StartOfWeek = 1;

		/// <summary>
		/// Gets the time of the day from when the display starts
		/// </summary>
		public static readonly double StartOfDay = 6;

		/// <summary>
		/// Gets the time this session starts
		/// </summary>
		public DateTime StartTime { get; private set; }

		/// <summary>
		/// Gets the time this session ends
		/// </summary>
		public DateTime EndTime { get => StartTime + Duration; }

		/// <summary>
		/// Gets the duration of this session
		/// </summary>
		public TimeSpan Duration { get; private set; }

		/// <summary>
		/// Gets where this session is held
		/// </summary>
		public string Location { get; private set; }

		/// <summary>
		/// Gets the number of the campus this session is held at, or -1 if online.
		/// This is only valid until the next <see cref="Model.VM.UpdateBuckets"/>
		/// </summary>
		public int CampusIndex { get; private set; }

		/// <summary>
		/// Gets whether or not this class is held online
		/// </summary>
		public bool IsOnline { get; private set; }

		/// <summary>
		/// Gets the course this session is held for
		/// </summary>
		public CourseHeader CourseHeader { get; private set; }

		/// <summary>
		/// Gets the <see cref="ClassType"/> this session is a part of
		/// </summary>
		public ClassType ClassType { get; private set; }

		/// <summary>
		/// Gets the <see cref="UniClass"/> this session is a part of
		/// </summary>
		public UniClass UniClass { get; private set; }

		private double _WeekOffset;
		/// <summary>
		/// Gets the time from the start of 
		/// the week (including time of day) represented in pixels
		/// </summary>
		/// <remarks>
		/// For compactness, this property is designed to show
		/// <see cref="StartTime"/>s from
		/// Monday to Friday, 6am to 6pm only.
		/// Hence, only 60 of the 168 hours in a week are represented
		/// </remarks>
		public double WeekOffset => _WeekOffset * PixelsPerHour;

		private double _DurationOffset;

		/// <summary>
		/// Gets the duration of this session represented as length in pixels
		/// </summary>
		public double DurationOffset => _DurationOffset * PixelsPerHour;

		public event PropertyChangedEventHandler? PropertyChanged;

		/// <summary>
		/// Calls property changed notifications on offset variables
		/// </summary>
		internal void InvalidateOffset()
		{
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WeekOffset)));
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DurationOffset)));
		}

		private int _InnerIndex;
		/// <summary>
		/// Gets the position of this session's marker among the visible sessions of the parent <see cref="WeekBucket"/>
		/// </summary>
		public int InnerIndex
		{
			get => _InnerIndex;
			internal set
			{
				if (_InnerIndex == value) return;
				_InnerIndex = value;
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InnerIndex)));
			}
		}

		/*// <summary> // Not needed
        /// Gets the index of the parent <see cref="WeekBucket"/>
        /// inside <see cref="UniModel.Buckets"/>
        /// </summary>
        internal int WeekIndex { get; set; }*/

		public Session(
			DateTime startTime,
			TimeSpan duration,
			string location,
			int campusIndex,
			bool isOnline,
			CourseHeader subjectHeader,
			ClassType classType,
			UniClass uniClass
			)
		{
			StartTime = startTime;
			Duration = duration;
			Location = location;
			CampusIndex = campusIndex;
			IsOnline = isOnline;
			CourseHeader = subjectHeader;
			ClassType = classType;
			UniClass = uniClass;

			// 24/7: WeekOffset = ((double)startTime.DayOfWeek) * 24 * PixelsPerHour + startTime.TimeOfDay.TotalHours * PixelsPerHour;
			_WeekOffset = ((double)startTime.DayOfWeek - StartOfWeek) * HoursPerDay + (startTime.TimeOfDay.TotalHours - StartOfDay);
			_DurationOffset = duration.TotalHours;
		}

		public override string ToString()
		{
			return $"{UniClass.Number}: {StartTime:ddd d MMM, HH:mm} - {StartTime + Duration:HH:mm}\n@ {Location}";
		}

		public int CompareTo(Session? other)
		{
			if (other == null) return 1;
			else return StartTime.CompareTo(other.StartTime);
		}
	}
}
