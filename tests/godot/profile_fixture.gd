extends RefCounted

# 旧的六职业和种子回归在已通关的隔离资料下运行。首启和职业锁走空目录，不能放宽产品判断。
static func unlocked(folder: String, library := false, search_page := false) -> void:
	var directory := folder.path_join("profile")
	assert(DirAccess.make_dir_recursive_absolute(directory) == OK)
	var file := FileAccess.open(directory.path_join("progress.json"), FileAccess.WRITE)
	assert(file != null)
	var pages := 8388607 if library else 0
	# 第 7 位是搜索页。路线档只持有该页，是否读过与二层的门型无关。
	var found := pages | (1 << 7) if search_page else pages
	file.store_string(JSON.stringify({"Version":1, "Badges":7167, "Pages":found, "ReadPages":pages}))
	file.close()


static func no_slots(folder: String) -> bool:
	for name in DirAccess.get_files_at(folder):
		if name != "desktop.json":
			return false
	return true
