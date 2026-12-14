package com.focusmanager.android.data

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase

@Database(
    entities = [SessionStateEntity::class],
    version = 1,
    exportSchema = false,
)
abstract class FocusManagerDatabase : RoomDatabase() {
    abstract fun sessionStateDao(): SessionStateDao

    companion object {
        private const val DATABASE_NAME = "focus_manager.db"

        fun create(context: Context): FocusManagerDatabase =
            Room.databaseBuilder(
                context.applicationContext,
                FocusManagerDatabase::class.java,
                DATABASE_NAME,
            ).build()

        fun createInMemory(context: Context): FocusManagerDatabase =
            Room.inMemoryDatabaseBuilder(
                context.applicationContext,
                FocusManagerDatabase::class.java,
            ).allowMainThreadQueries().build()
    }
}
